using System.Text;
using Microsoft.CodeAnalysis.Text;
using Styly.Testing;

namespace Styly.Tests.Testing;

public partial class BlockingTaskFixerTests
{
    [Fact]
    public void ParseBuildWarnings_FindsOnlyReportedXUnit1031Sites()
    {
        const string log = """
            /repo/Tests.cs(4,23): warning xUnit1031: Do not use blocking task operations
            /repo/Tests.cs(4,23): warning xUnit1031: Do not use blocking task operations
            /repo/Tests.cs(5,27): warning xUnit1051: Pass token
            Warning: /repo/Tests.cs(8,44): error XUNIT1031: Do not block
            """;
        BlockingTaskFixer.ParseBuildWarnings(log).Should().Equal(
        [
            ("/repo/Tests.cs", 4, 23),
            ("/repo/Tests.cs", 8, 44)
        ]);
    }

    [Fact]
    public void ParseSarif_OnlyReadsXUnit1031RegionsFromSarif1And2()
    {
        const string sarif = /*lang=json,strict*/ """
            {"runs":[{"results":[
              {"ruleId":"xUnit1031","locations":[{"resultFile":{"uri":"file:///repo/Tests.cs","region":{"startLine":3,"startColumn":21,"endLine":3,"endColumn":48}}}]},
              {"ruleId":"xUnit1051","locations":[{"resultFile":{"uri":"file:///repo/Tests.cs","region":{"startLine":3,"startColumn":21,"endLine":3,"endColumn":48}}}]},
              {"rule":{"id":"xUnit1031"},"locations":[{"physicalLocation":{"artifactLocation":{"uri":"/repo/MoreTests.cs"},"region":{"charOffset":12,"charLength":6}}}]}
            ]}]}
            """;
        BlockingTaskFixer.ParseSarif(sarif).Should().Equal(
        [
            new BlockingTaskFixSite(Path.GetFullPath("/repo/Tests.cs"), -1, 0, 3, 21, 3, 48),
            new BlockingTaskFixSite(Path.GetFullPath("/repo/MoreTests.cs"), 12, 6)
        ]);
        BlockingTaskFixer.ParseSarif("not JSON").Should().BeEmpty();
        BlockingTaskFixer.ParseSarif("{}").Should().BeEmpty();
    }

    [Fact]
    public void ApplyToFile_TuiStyleTimedWaitsAndResults_ConvertsOneTestAndKeepsTimeouts()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = """
            class TuiThemeTests
            {
                [Fact]
                public void MultilinePrompt_CanBeSentByEnterOrF2()
                {
                    Assert.True(received.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
                    Assert.Equal("a", received.Task.Result);
                    Assert.True(received.Task.Wait(TimeSpan.FromSeconds(5)));
                    Assert.Equal("b", received.Task.Result);
                }
            }
            """;
        string crlf = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        try
        {
            File.WriteAllText(file, crlf, new UTF8Encoding(true));
            BlockingTaskFixSite[] sites =
            [
                SiteOf(file, crlf, "Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken)"),
                SiteOf(file, crlf, "Result"),
                SiteOf(file, crlf, "Wait(TimeSpan.FromSeconds(5))"),
                SiteOf(file, crlf, "Result", occurrence: 1)
            ];
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file, sites, supportsWaitAsync: true);

            result.Should().Be(new BlockingTaskFixFileResult(4, 0));
            string updated = File.ReadAllText(file);
            updated.Should().Contain("public async global::System.Threading.Tasks.Task MultilinePrompt_CanBeSentByEnterOrF2()");
            updated.Should().Contain("await received.Task.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);");
            updated.Should().Contain("await received.Task.WaitAsync(TimeSpan.FromSeconds(5));");
            updated.Should().Contain("Assert.Equal(\"a\", await received.Task);");
            updated.Should().Contain("Assert.Equal(\"b\", await received.Task);");
            updated.Replace("\r\n", "", StringComparison.Ordinal).Should().NotContain("\n");
            File.ReadAllBytes(file).Take(3).Should().Equal([0xEF, 0xBB, 0xBF]);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_ThreeTuiTests_ResolveAllSevenTimedWaitsAndThreeResults()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string wait = "Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken)";
        const string source = """
            class TuiThemeTests
            {
                [Fact] public void Commands_AreDiscoverableFilterableAndPreserveDrafts()
                {
                    Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
                    Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
                    Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
                }
                [Fact] public void Status_TracksTransportChanges_AndBusySubmissionsKeepTheDraft()
                {
                    Assert.True(started.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
                }
                [Fact] public void MultilinePrompt_CanBeSentByEnterOrF2_WithoutLosingWhitespace()
                {
                    Assert.True(received.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
                    Assert.Equal("a", received.Task.Result);
                    Assert.True(received.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
                    Assert.Equal("b", received.Task.Result);
                    Assert.True(received.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
                    Assert.Equal("c", received.Task.Result);
                }
            }
            """;
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixSite[] sites =
            [
                .. Enumerable.Range(0, 7)
                                .Select(index => SiteOf(file, source, wait, index))
,
                .. Enumerable.Range(0, 3).Select(index => SiteOf(file, source, "Result", index)),
            ];

            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file, sites, supportsWaitAsync: true);
            result.Should().Be(new BlockingTaskFixFileResult(10, 0));
            string updated = File.ReadAllText(file);
            MyRegex.Count(updated).Should().Be(3);
            System.Text.RegularExpressions.Regex.Count(updated, "WaitAsync\\(TimeSpan.FromSeconds\\(5\\)").Should().Be(7);
            updated.Should().Contain("Assert.Equal(\"a\", await received.Task);");
            updated.Should().Contain("Assert.Equal(\"b\", await received.Task);");
            updated.Should().Contain("Assert.Equal(\"c\", await received.Task);");
            updated.Should().NotContain("(await received.Task)");
            updated.Should().NotContain(".Wait(");
            updated.Should().NotContain(".Result");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_AlreadyAsyncTask_OnlyRewritesReportedResult()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = "class Tests { [Fact] public async Task Example() { Assert.Equal(3, job.Result); } }\n";
        try
        {
            File.WriteAllText(file, source, new UTF8Encoding(false));
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file,
                [SiteOf(file, source, "Result")], supportsWaitAsync: false);
            result.FixedCount.Should().Be(1);
            File.ReadAllText(file).Should().Be("class Tests { [Fact] public async Task Example() { Assert.Equal(3, await job); } }\n");
            File.ReadAllBytes(file)[0].Should().NotBe(0xEF);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_CharOffsetMustMatchTheExactAnalyzerSpan()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = "class Tests { [Fact] public void Example() { Assert.Equal(3, job.Result); } }\n";
        try
        {
            File.WriteAllText(file, source);
            int start = source.IndexOf("Result", StringComparison.Ordinal);
            BlockingTaskFixSite site = new(file, start, "Result".Length);
            BlockingTaskFixer.ApplyToFile(file, [site with { CharLength = 5 }], false)
                .Should().Be(new BlockingTaskFixFileResult(0, 1));
            File.ReadAllText(file).Should().Be(source);
            BlockingTaskFixer.ApplyToFile(file, [site], false)
                .Should().Be(new BlockingTaskFixFileResult(1, 0));
            File.ReadAllText(file).Should().Contain("Assert.Equal(3, await job);");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_ExistingShortTaskUsage_UsesIdiomaticAsyncTask()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = """
            namespace CherryCode.Tests;
            class TuiThemeTests
            {
                [Fact] public void Example()
                {
                    _ = Task.CompletedTask;
                    job.Wait();
                }
            }
            """;
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixer.ApplyToFile(file, [SiteOf(file, source, "Wait()")], supportsWaitAsync: false)
                .Should().Be(new BlockingTaskFixFileResult(1, 0));

            string updated = File.ReadAllText(file);
            updated.Should().Contain("public async Task Example()");
            updated.Should().Contain("await job;");
            updated.Should().NotContain("async global::System.Threading.Tasks.Task");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("using System.Threading.Tasks; class Tests { [Fact] public void Example() { job.Wait(); } }\n")]
    [InlineData("namespace Example { using System.Threading.Tasks; class Tests { [Fact] public void Example() { job.Wait(); } } }\n")]
    public void ApplyToFile_ImportedTask_UsesIdiomaticAsyncTask(string source)
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixer.ApplyToFile(file, [SiteOf(file, source, "Wait()")], supportsWaitAsync: false)
                .Should().Be(new BlockingTaskFixFileResult(1, 0));

            File.ReadAllText(file).Should().Contain("public async Task Example() { await job; }");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_ShadowedTask_KeepsQualifiedReturnType()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = "using System.Threading.Tasks; class Tests<Task> { [Fact] public void Example() { job.Wait(); } }\n";
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixer.ApplyToFile(file, [SiteOf(file, source, "Wait()")], supportsWaitAsync: false)
                .Should().Be(new BlockingTaskFixFileResult(1, 0));

            File.ReadAllText(file).Should().Contain("public async global::System.Threading.Tasks.Task Example() { await job; }");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_TaskAlias_DoesNotUseShadowedShortName()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = "using Task = Custom.Task; class Tests { [Fact] public void Example() { _ = Task.CompletedTask; job.Wait(); } }\n";
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixer.ApplyToFile(file, [SiteOf(file, source, "Wait()")], supportsWaitAsync: false)
                .Should().Be(new BlockingTaskFixFileResult(1, 0));

            File.ReadAllText(file).Should().Contain("public async global::System.Threading.Tasks.Task Example()");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_PlainWaitAndDirectAwaiter_GetAwaited()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = "class Tests { [Fact] public void Example() { job.Wait(); Assert.Equal(3, other.GetAwaiter().GetResult()); } }\n";
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file,
                [SiteOf(file, source, "Wait()"), SiteOf(file, source, "GetResult()")], supportsWaitAsync: false);
            result.Should().Be(new BlockingTaskFixFileResult(2, 0));
            File.ReadAllText(file).Should().Contain("public async global::System.Threading.Tasks.Task Example() { await job; Assert.Equal(3, await other); }");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_InterpolatedAssertArgument_DoesNotIntroduceSA1119()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = """
            class Tests
            {
                [Fact] public void Example()
                {
                    Assert.Equal($"third{Environment.NewLine}x", received.Task.Result);
                    Assert.Equal("other", another.GetAwaiter().GetResult());
                }
            }
            """;
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file,
                [SiteOf(file, source, "Result"), SiteOf(file, source, "GetResult()")], supportsWaitAsync: false);

            result.Should().Be(new BlockingTaskFixFileResult(2, 0));
            string updated = File.ReadAllText(file);
            updated.Should().Contain("Assert.Equal($\"third{Environment.NewLine}x\", await received.Task);");
            updated.Should().Contain("Assert.Equal(\"other\", await another);");
            updated.Should().NotContain("(await received.Task)");
            updated.Should().NotContain("(await another)");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_InitializersAssignmentsAndConditions_OmitRedundantParentheses()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = """
            class Tests
            {
                [Fact] public void Example()
                {
                    bool ready = first.Result;
                    ready = second.GetAwaiter().GetResult();
                    if (third.Result)
                        Assert.True(ready);
                }
            }
            """;
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file,
            [
                SiteOf(file, source, "Result"),
                SiteOf(file, source, "GetResult()"),
                SiteOf(file, source, "Result", occurrence: 2)
            ], supportsWaitAsync: false);

            result.Should().Be(new BlockingTaskFixFileResult(3, 0));
            string updated = File.ReadAllText(file);
            updated.Should().Contain("bool ready = await first;");
            updated.Should().Contain("ready = await second;");
            updated.Should().Contain("if (await third)");
            updated.Should().NotContain("(await first)");
            updated.Should().NotContain("(await second)");
            updated.Should().NotContain("if ((await third))");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_ChainedMembers_KeepParenthesesNeededForAwait()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = """
            class Tests
            {
                [Fact] public void Example()
                {
                    Assert.True(job.Result.IsReady);
                    Assert.True((other.Result).IsReady);
                    Assert.Equal(3, count.GetAwaiter().GetResult().Length);
                }
            }
            """;
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file,
            [
                SiteOf(file, source, "Result"),
                SiteOf(file, source, "Result", occurrence: 1),
                SiteOf(file, source, "GetResult()")
            ], supportsWaitAsync: false);

            result.Should().Be(new BlockingTaskFixFileResult(3, 0));
            string updated = File.ReadAllText(file);
            updated.Should().Contain("Assert.True((await job).IsReady);");
            updated.Should().Contain("Assert.True((await other).IsReady);");
            updated.Should().Contain("Assert.Equal(3, (await count).Length);");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_TokenOnlyWait_CanUseWaitAsyncOnNet6()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = "class Tests { [Fact] public void Example() { job.Wait(Xunit.TestContext.Current.CancellationToken); } }\n";
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file,
                [SiteOf(file, source, "Wait(Xunit.TestContext.Current.CancellationToken)")], supportsWaitAsync: true);
            result.FixedCount.Should().Be(1);
            File.ReadAllText(file).Should().Contain("await job.WaitAsync(Xunit.TestContext.Current.CancellationToken);");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_UnsupportedSiteInOneTest_DoesNotPartlyConvertItOrOtherTests()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = """
            class Tests
            {
                [Fact] public void Mixed() { Assert.True(first.Wait(TimeSpan.FromSeconds(5))); second.Wait(5000); }
                [Fact] public void Safe() { Assert.Equal(1, third.Result); }
            }
            """;
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file,
            [
                SiteOf(file, source, "Wait(TimeSpan.FromSeconds(5))"),
                SiteOf(file, source, "Wait(5000)"),
                SiteOf(file, source, "Result")
            ], supportsWaitAsync: true);
            result.Should().Be(new BlockingTaskFixFileResult(1, 2));
            string updated = File.ReadAllText(file);
            updated.Should().Contain("public void Mixed() { Assert.True(first.Wait(TimeSpan.FromSeconds(5))); second.Wait(5000); }");
            updated.Should().Contain("public async global::System.Threading.Tasks.Task Safe() { Assert.Equal(1, await third); }");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_OldFrameworkOrUnrecognizedAssert_LeavesTimedWaitsReported()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = """
            class Tests
            {
                [Fact] public void Timed() { Assert.True(first.Wait(TimeSpan.FromSeconds(5))); }
                [Fact] public void Message() { Assert.True(second.Wait(TimeSpan.FromSeconds(5)), "not ready"); }
                [Fact] public void Direct() { Assert.True(third.Wait(5000)); }
                [Fact] public void Safe() { Assert.Equal(1, fourth.Result); }
            }
            """;
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file,
            [
                SiteOf(file, source, "Wait(TimeSpan.FromSeconds(5))"),
                SiteOf(file, source, "Wait(TimeSpan.FromSeconds(5))", occurrence: 1),
                SiteOf(file, source, "Wait(5000)"),
                SiteOf(file, source, "Result")
            ], supportsWaitAsync: false);
            result.Should().Be(new BlockingTaskFixFileResult(1, 3));
            File.ReadAllText(file).Should().Contain("public void Timed()");
            File.ReadAllText(file).Should().Contain("public void Message()");
            File.ReadAllText(file).Should().Contain("public void Direct()");
            File.ReadAllText(file).Should().Contain("public async global::System.Threading.Tasks.Task Safe()");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ApplyToFile_StaleSpanOrNonFactAndComments_AreNeverRewritten()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cs");
        const string source = """
            class Tests
            {
                [Fact] public void Timed() { Assert.True(first.Wait(/*time*/ TimeSpan.FromSeconds(5))); }
                public void NotATest() { Assert.Equal(1, second.Result); }
                [Theory] public void Stale() { Assert.Equal(1, third.Result); }
            }
            """;
        try
        {
            File.WriteAllText(file, source);
            BlockingTaskFixSite stale = SiteOf(file, source, "Result", occurrence: 1) with { EndColumn = 1 };
            BlockingTaskFixFileResult result = BlockingTaskFixer.ApplyToFile(file,
            [
                SiteOf(file, source, "Wait(/*time*/ TimeSpan.FromSeconds(5))"),
                SiteOf(file, source, "Result"),
                stale
            ], supportsWaitAsync: true);
            result.Should().Be(new BlockingTaskFixFileResult(0, 3));
            File.ReadAllText(file).Should().Be(source);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static BlockingTaskFixSite SiteOf(string file, string text, string fragment, int occurrence = 0)
    {
        int start = -1;
        for (int index = 0; index <= occurrence; index++)
        {
            start = text.IndexOf(fragment, start + 1, StringComparison.Ordinal);
        }

        start.Should().BeGreaterThanOrEqualTo(0);
        SourceText source = SourceText.From(text);
        TextLine first = source.Lines.GetLineFromPosition(start);
        TextLine last = source.Lines.GetLineFromPosition(start + fragment.Length - 1);
        return new(file, -1, 0, first.LineNumber + 1, start - first.Start + 1,
            last.LineNumber + 1, start + fragment.Length - last.Start + 1);
    }

    [System.Text.RegularExpressions.GeneratedRegex("public async global::System.Threading.Tasks.Task")]
    private static partial System.Text.RegularExpressions.Regex MyRegex { get; }
}
