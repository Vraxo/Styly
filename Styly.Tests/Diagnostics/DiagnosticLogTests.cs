using Styly.Diagnostics;

namespace Styly.Tests.Diagnostics;

public class DiagnosticLogTests
{
    [Theory]
    [InlineData("CS8600")]
    [InlineData("CS8602")]
    [InlineData("CS8604")]
    [InlineData("CS8629")]
    [InlineData("CA1305")]
    [InlineData("CA1310")]
    [InlineData("CA1859")]
    [InlineData("CA2201")]
    [InlineData("CA1061")]
    [InlineData("CA1852")]
    [InlineData("xUnit1031")]
    [InlineData("xUnit1051")]
    [InlineData("xUnit2017")]
    [InlineData("NETSDK1236")]
    public void DiagnosticLog_RecognizesSupportedDiagnostic(string id)
    {
        string log = $"Warning: C:\\repo\\File.cs(10,2): warning {id}: Example [App.csproj]";
        DiagnosticFinding finding = DiagnosticLog.Parse(log).Should().ContainSingle().Which;
        finding.Id.Should().Be(id);
        string.IsNullOrWhiteSpace(SupportedDiagnostics.Rules[id].Guidance).Should().BeFalse();
    }

    [Fact]
    public void DiagnosticLog_DeduplicatesBuildSummaryButKeepsDifferentFiles()
    {
        const string line = "a.cs(1,2): warning CA1852: Seal A [App.csproj]";
        string log = $"{line}\n{line}\nb.cs(1,2): warning CA1852: Seal A [App.csproj]";
        DiagnosticLog.Parse(log).Count.Should().Be(2);
    }

    [Fact]
    public void DiagnosticLog_IgnoresUnsupportedWarningsAndIncidentalIds()
    {
        DiagnosticLog.Parse("warning CS0168: unused variable\nDocumentation mentions CA1852.").Should().BeEmpty();
    }

    [Fact]
    public void DiagnosticLog_RecognizesWarningsAsErrorsAndCaseInsensitiveIds()
    {
        DiagnosticLog.Parse("error ca1852: Seal A").Should().ContainSingle().Which.Id.Should().Be("CA1852");
        DiagnosticLog.Parse("warning XUNIT1051: Use a token").Should().ContainSingle().Which.Id.Should().Be("xUnit1051");
        DiagnosticLog.Parse("warning XUNIT2017: Use Assert.Contains").Should().ContainSingle().Which.Id.Should().Be("xUnit2017");
    }

    [Fact]
    public void DiagnosticLog_RecognizesXunitCancellationWarningInBuildLine()
    {
        const string line = @"tests\Lattice.Runtime.Tests\ObjectiveSessionTests.cs(1498,28): warning xUnit1051: Calls to methods which accept CancellationToken should use TestContext.Current.CancellationToken to allow test cancellation to be more responsive. ([https://xunit.net/xunit.analyzers/rules/xUnit1051])";
        DiagnosticFinding finding = DiagnosticLog.Parse(line).Should().ContainSingle().Which;
        finding.Id.Should().Be("xUnit1051");
        SupportedDiagnostics.Rules[finding.Id].Guidance.Should().Contain("TestContext.Current.CancellationToken");
    }

    [Fact]
    public void DiagnosticLog_RecognizesXunitAssertContainsWarningInBuildLine()
    {
        const string line = @"tests\Lattice.Core.Tests\Language\EnglishLexiconTests.cs(46,9): warning xUnit2017: Do not use Assert.True() to check if a value exists in a collection. Use Assert.Contains instead. ([https://xunit.net/xunit.analyzers/rules/xUnit2017])";
        DiagnosticFinding finding = DiagnosticLog.Parse(line).Should().ContainSingle().Which;
        finding.Id.Should().Be("xUnit2017");
        SupportedDiagnostics.Rules[finding.Id].Guidance.Should().Contain("Assert.Contains");
    }

    [Fact]
    public void DiagnosticLog_OnlyConservativeSdkFixesAreOffered()
    {
        SupportedDiagnostics.Rules.Values.Where(rule => rule.OfferSdkFix).Select(rule => rule.Id).OrderBy(id => id).ToArray().Should().Equal(["CA1852", "CA1859", "xUnit1051", "xUnit2017"]);
        SupportedDiagnostics.Rules["xUnit1031"].OfferNativeFix.Should().BeTrue();
        SupportedDiagnostics.Rules["xUnit1031"].OfferSdkFix.Should().BeFalse();
        SupportedDiagnostics.SdkFixableRuleIds.Should().NotContain("xUnit1031");
        SupportedDiagnostics.FixableRuleIds.Should().Contain("xUnit1031");
    }

    [Fact]
    public void DiagnosticLog_OnlySelectionIsCanonicalizedAndValidated()
    {
        SupportedDiagnostics.NormalizeOnly(["xunit1051, CA1852", "xUnit1051"])
            .Should().Equal(["CA1852", "xUnit1051"]);
        SupportedDiagnostics.NormalizeOnly(["xunit1031"]).Should().Equal(["xUnit1031"]);
        SupportedDiagnostics.NormalizeOnly([]).Should().BeEmpty();
        SupportedDiagnostics.NormalizeOnly(null).Should().BeEmpty();
        ((Action)(() => SupportedDiagnostics.NormalizeOnly(["CS8602"]))).Should().Throw<InvalidDataException>();
        ((Action)(() => SupportedDiagnostics.NormalizeOnly(["NOPE9999"]))).Should().Throw<InvalidDataException>();
        // --only applies the named rule's file preference, and nothing else's.
        Styly.Core.DiagnosticOptions options = new() { Testing = new() { UseTestCancellationToken = "off" } };
        SupportedDiagnostics.EnabledFixes(options, ["xUnit1051"]).Should().BeEmpty();
        SupportedDiagnostics.EnabledFixes(options).Should().NotContain("xUnit1051");
        options.Testing.UseTestCancellationToken = "fix";
        SupportedDiagnostics.EnabledFixes(options, ["xUnit1051"]).Should().Equal(["xUnit1051"]);
        SupportedDiagnostics.EnabledFindings("warning xUnit1051: Use token\nwarning CA1852: Seal A", options, ["xUnit1051"])
            .Should().ContainSingle().Which.Id.Should().Be("xUnit1051");
    }

    [Fact]
    public void DiagnosticLog_FixArgumentsCanRestrictToOneRuleAndOneFile()
    {
        string[] arguments = [.. SdkDiagnostics.FixArguments("App.csproj", ["xUnit1051"], ["Tests/Foo.cs"])];
        arguments.Should().Contain("xUnit1051");
        arguments.Should().NotContain("CA1852");
        // --include and its paths come last, as separate argv entries.
        arguments.SkipWhile(arg => arg != "--include").Should().Equal(["--include", "Tests/Foo.cs"]);
        ((Action)(() => SdkDiagnostics.FixArguments("App.csproj", ["xUnit1031"])))
            .Should().Throw<ArgumentException>();
        ((Action)(() => SdkDiagnostics.FixArguments("App.csproj", [])))
            .Should().Throw<ArgumentException>();
    }

    private static readonly string[] expectation = new[] { "-p:ErrorLog=out.sarif" };

    [Fact]
    public void SarifBuildArguments_AddsErrorLogToBuildArguments()
    {
        string[] arguments = [.. SdkDiagnostics.SarifBuildArguments("App.csproj", "out.sarif")];
        arguments.Should().StartWith(SdkDiagnostics.BuildArguments("App.csproj"));
        arguments.Should().Contain("--no-dependencies");
        arguments.Should().EndWith(expectation);
    }

    [Fact]
    public void DiagnosticLog_ProjectPathIsPassedAsSingleArgument()
    {
        const string path = "/repo with spaces/App.csproj";
        SdkDiagnostics.BuildArguments(path).Should().Contain(path);
        SdkDiagnostics.FixArguments(path).Should().Contain(path);
        SdkDiagnostics.FixArguments(path).Should().Contain("xUnit1051");
        SdkDiagnostics.FixArguments(path).Should().Contain("xUnit2017");
        SdkDiagnostics.FixArguments(path).Should().NotContain("xUnit1031");
        SdkDiagnostics.FixArguments(path).Should().NotContain("CS8602");
    }
}
