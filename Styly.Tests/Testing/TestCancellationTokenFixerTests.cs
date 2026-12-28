using Styly.Testing;

namespace Styly.Tests.Testing;

public class TestCancellationTokenFixerTests
{
    [Fact]
    public void Rewrite_OmittedToken_AppendsPositionalTestToken()
    {
        const string source = "await Task.Delay(100);\n";
        (string result, int fixedCount) = TestCancellationTokenFixer.Rewrite(source, [SpanOf(source, "Task.Delay(100)")]);
        fixedCount.Should().Be(1);
        result.Should().Be("await Task.Delay(100, Xunit.TestContext.Current.CancellationToken);\n");
    }

    [Fact]
    public void Rewrite_BareDefaultToken_IsReplaced()
    {
        const string source = "await FooAsync(default);\n";
        (string result, int fixedCount) = TestCancellationTokenFixer.Rewrite(source, [SpanOf(source, "FooAsync(default)")]);
        fixedCount.Should().Be(1);
        result.Should().Be("await FooAsync(Xunit.TestContext.Current.CancellationToken);\n");
    }

    [Fact]
    public void Rewrite_TypedDefaultToken_IsReplaced()
    {
        const string source = "await FooAsync(default(CancellationToken));\n";
        (string result, int fixedCount) = TestCancellationTokenFixer.Rewrite(source, [SpanOf(source, "FooAsync(default(CancellationToken))")]);
        fixedCount.Should().Be(1);
        result.Should().Be("await FooAsync(Xunit.TestContext.Current.CancellationToken);\n");
    }

    [Fact]
    public void Rewrite_NamedDefaultToken_KeepsArgumentName()
    {
        const string source = "await FooAsync(ct: default);\n";
        (string result, int fixedCount) = TestCancellationTokenFixer.Rewrite(source, [SpanOf(source, "FooAsync(ct: default)")]);
        fixedCount.Should().Be(1);
        result.Should().Be("await FooAsync(ct: Xunit.TestContext.Current.CancellationToken);\n");
    }

    [Fact]
    public void Rewrite_OmittedTokenWithNamedArguments_IsLeftAlone()
    {
        // Appending a positional token after a named argument would not
        // compile, and the parameter name cannot be known syntactically.
        const string source = "await FooAsync(path, name: \"x\");\n";
        (string result, int fixedCount) = TestCancellationTokenFixer.Rewrite(source, [SpanOf(source, "FooAsync(path, name: \"x\")")]);
        fixedCount.Should().Be(0);
        result.Should().Be(source);
    }

    [Fact]
    public void Rewrite_ExactInnerSpanInChain_OnlyInnerCallIsFixed()
    {
        const string source = "var result = LoadAsync(path).GetAwaiter().GetResult();\n";
        (string result, int fixedCount) = TestCancellationTokenFixer.Rewrite(source, [SpanOf(source, "LoadAsync(path)")]);
        fixedCount.Should().Be(1);
        result.Should().Be("var result = LoadAsync(path, Xunit.TestContext.Current.CancellationToken).GetAwaiter().GetResult();\n");
    }

    [Fact]
    public void Rewrite_InnerInvocationAsBareArgument_UsesInnermostNodeForTie()
    {
        const string source = "Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5)));\r\n";
        (string result, int fixedCount) = TestCancellationTokenFixer.Rewrite(source,
            [SpanOf(source, "completed.Task.Wait(TimeSpan.FromSeconds(5))")]);

        fixedCount.Should().Be(1);
        result.Should().Be("Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));\r\n");
    }

    [Fact]
    public void Rewrite_NonInvocationSpan_StaysUnchanged()
    {
        const string source = "Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5)));\r\n";
        TokenRewriteResult result = TestCancellationTokenFixer.RewriteDetailed(source,
            [SpanOf(source, "completed.Task")]);

        result.FixedCount.Should().Be(0);
        result.SkippedUnmatched.Should().Be(1);
        result.Text.Should().Be(source);
    }

    [Fact]
    public void Rewrite_MultipleSitesInOneFile_AllAreFixed()
    {
        const string source = "await FirstAsync(1);\nawait SecondAsync(2, default);\n";
        (string result, int fixedCount) = TestCancellationTokenFixer.Rewrite(source,
        [
            SpanOf(source, "FirstAsync(1)"),
            SpanOf(source, "SecondAsync(2, default)")
        ]);
        fixedCount.Should().Be(2);
        result.Should().Be("await FirstAsync(1, Xunit.TestContext.Current.CancellationToken);\nawait SecondAsync(2, Xunit.TestContext.Current.CancellationToken);\n");
    }

    [Fact]
    public void ParseSarif_ExtractsOnlyXUnit1051SitesWithExactSpans()
    {
        const string sarif = /*lang=json,strict*/ """{"runs":[{"results":[{"ruleId":"xUnit1051","locations":[{"physicalLocation":{"artifactLocation":{"uri":"/repo/ThemeTests.cs"},"region":{"charOffset":6,"charLength":15}}}]},{"ruleId":"CA1852","locations":[{"physicalLocation":{"artifactLocation":{"uri":"/repo/Other.cs"},"region":{"charOffset":0,"charLength":3}}}]}]}]}""";
        IReadOnlyList<CancellationTokenFixSite> sites = TestCancellationTokenFixer.ParseSarif(sarif);
        sites.Should().ContainSingle().Which.Should().Be(new CancellationTokenFixSite(Path.GetFullPath("/repo/ThemeTests.cs"), 6, 15));
    }

    [Fact]
    public void ParseSarif_LineColumnRegion_ExtractsSiteWithLineFields()
    {
        // Some SARIF writers omit charOffset/charLength and only carry
        // line/column fields (with SARIF defaults for the rest).
        const string sarif = /*lang=json,strict*/ """{"runs":[{"results":[{"ruleId":"xUnit1051","locations":[{"physicalLocation":{"artifactLocation":{"uri":"/repo/ThemeTests.cs"},"region":{"startLine":3,"startColumn":7,"endLine":3,"endColumn":22}}}]}]}]}""";
        IReadOnlyList<CancellationTokenFixSite> sites = TestCancellationTokenFixer.ParseSarif(sarif);
        sites.Should().ContainSingle().Which.Should().Be(
            new CancellationTokenFixSite(Path.GetFullPath("/repo/ThemeTests.cs"), -1, 0, 3, 7, 3, 22));
    }

    [Fact]
    public async Task ApplyToFile_LineColumnSite_ResolvesSpanAndFixes()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        try
        {
            await File.WriteAllTextAsync(file, "await LoadAsync(path);\n");
            // Line 1, columns 7..22 (endColumn exclusive) is "LoadAsync(path)".
            TokenFixFileResult result = TestCancellationTokenFixer.ApplyToFile(file,
                [new(file, -1, 0, 1, 7, 1, 22)]);
            result.FixedCount.Should().Be(1);
            (await File.ReadAllTextAsync(file)).Should().Be("await LoadAsync(path, Xunit.TestContext.Current.CancellationToken);\n");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ParseSarif_V1ResultFileRegion_ExtractsSite()
    {
        // Roslyn's default error log is SARIF 1.0: uri and region are
        // both inside resultFile, with line/column fields only.
        const string sarif = /*lang=json,strict*/ """{"version":"1.0.0","runs":[{"results":[{"ruleId":"xUnit1051","locations":[{"resultFile":{"uri":"/repo/ThemeTests.cs","region":{"startLine":228,"startColumn":25,"endLine":228,"endColumn":40}}}]}]}]}""";
        IReadOnlyList<CancellationTokenFixSite> sites = TestCancellationTokenFixer.ParseSarif(sarif);
        sites.Should().ContainSingle().Which.Should().Be(
            new CancellationTokenFixSite(Path.GetFullPath("/repo/ThemeTests.cs"), -1, 0, 228, 25, 228, 40));
    }

    [Fact]
    public void ParseSarif_MalformedJson_ReturnsNoSites()
    {
        TestCancellationTokenFixer.ParseSarif("not json").Should().BeEmpty();
        TestCancellationTokenFixer.ParseSarif(null).Should().BeEmpty();
        TestCancellationTokenFixer.ParseSarif("{}").Should().BeEmpty();
    }

    [Fact]
    public void IsIncluded_MatchesWorkspaceRelativeAndGlobIncludes()
    {
        TestCancellationTokenFixer.IsIncluded("/repo/tests/FooTests.cs", []).Should().BeTrue();
        TestCancellationTokenFixer.IsIncluded("/repo/tests/FooTests.cs", ["tests/FooTests.cs"]).Should().BeTrue();
        TestCancellationTokenFixer.IsIncluded("/repo/tests/FooTests.cs", ["tests\\FooTests.cs"]).Should().BeTrue();
        TestCancellationTokenFixer.IsIncluded("/repo/tests/FooTests.cs", ["tests/BarTests.cs"]).Should().BeFalse();
        TestCancellationTokenFixer.IsIncluded("/repo/tests/FooTests.cs", ["tests/*Tests.cs"]).Should().BeTrue();
        TestCancellationTokenFixer.IsIncluded("/repo/tests/FooTests.cs", ["src/**"]).Should().BeFalse();
    }

    [Fact]
    public void IsIncluded_WithWorkspace_AnchorsFilesFoldersAndGlobs()
    {
        TestCancellationTokenFixer.IsIncluded("/repo/tests/FooTests.cs", ["tests/FooTests.cs"], "/repo").Should().BeTrue();
        TestCancellationTokenFixer.IsIncluded("/repo/tests/FooTests.cs", ["tests/"], "/repo").Should().BeTrue();
        TestCancellationTokenFixer.IsIncluded("/repo/tests/FooTests.cs", ["tests/*.cs"], "/repo").Should().BeTrue();
        TestCancellationTokenFixer.IsIncluded("/other/tests/FooTests.cs", ["tests/"], "/repo").Should().BeFalse();
        TestCancellationTokenFixer.IsIncluded("/repo/tests/Other.cs", ["tests/FooTests.cs"], "/repo").Should().BeFalse();
    }

    private static (int Start, int Length) SpanOf(string text, string fragment)
    {
        int start = text.IndexOf(fragment, StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0);
        return (start, fragment.Length);
    }
}
