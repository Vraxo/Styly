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
    [InlineData("xUnit1051")]
    [InlineData("xUnit2017")]
    [InlineData("NETSDK1236")]
    public void DiagnosticLog_RecognizesSupportedDiagnostic(string id)
    {
        string log = $"Warning: C:\\repo\\File.cs(10,2): warning {id}: Example [App.csproj]";
        DiagnosticFinding finding = Assert.Single(DiagnosticLog.Parse(log));
        Assert.Equal(id, finding.Id);
        Assert.False(string.IsNullOrWhiteSpace(SupportedDiagnostics.Rules[id].Guidance));
    }

    [Fact]
    public void DiagnosticLog_DeduplicatesBuildSummaryButKeepsDifferentFiles()
    {
        const string line = "a.cs(1,2): warning CA1852: Seal A [App.csproj]";
        string log = $"{line}\n{line}\nb.cs(1,2): warning CA1852: Seal A [App.csproj]";
        Assert.Equal(2, DiagnosticLog.Parse(log).Count);
    }

    [Fact]
    public void DiagnosticLog_IgnoresUnsupportedWarningsAndIncidentalIds()
    {
        Assert.Empty(DiagnosticLog.Parse("warning CS0168: unused variable\nDocumentation mentions CA1852."));
    }

    [Fact]
    public void DiagnosticLog_RecognizesWarningsAsErrorsAndCaseInsensitiveIds()
    {
        Assert.Equal("CA1852", Assert.Single(DiagnosticLog.Parse("error ca1852: Seal A")).Id);
        Assert.Equal("xUnit1051", Assert.Single(DiagnosticLog.Parse("warning XUNIT1051: Use a token")).Id);
        Assert.Equal("xUnit2017", Assert.Single(DiagnosticLog.Parse("warning XUNIT2017: Use Assert.Contains")).Id);
    }

    [Fact]
    public void DiagnosticLog_RecognizesXunitCancellationWarningInBuildLine()
    {
        const string line = @"tests\Lattice.Runtime.Tests\ObjectiveSessionTests.cs(1498,28): warning xUnit1051: Calls to methods which accept CancellationToken should use TestContext.Current.CancellationToken to allow test cancellation to be more responsive. ([https://xunit.net/xunit.analyzers/rules/xUnit1051])";
        DiagnosticFinding finding = Assert.Single(DiagnosticLog.Parse(line));
        Assert.Equal("xUnit1051", finding.Id);
        Assert.Contains("TestContext.Current.CancellationToken", SupportedDiagnostics.Rules[finding.Id].Guidance);
    }

    [Fact]
    public void DiagnosticLog_RecognizesXunitAssertContainsWarningInBuildLine()
    {
        const string line = @"tests\Lattice.Core.Tests\Language\EnglishLexiconTests.cs(46,9): warning xUnit2017: Do not use Assert.True() to check if a value exists in a collection. Use Assert.Contains instead. ([https://xunit.net/xunit.analyzers/rules/xUnit2017])";
        DiagnosticFinding finding = Assert.Single(DiagnosticLog.Parse(line));
        Assert.Equal("xUnit2017", finding.Id);
        Assert.Contains("Assert.Contains", SupportedDiagnostics.Rules[finding.Id].Guidance);
    }

    [Fact]
    public void DiagnosticLog_OnlyConservativeSdkFixesAreOffered()
    {
        Assert.Equal(new[] { "CA1852", "CA1859", "xUnit1051", "xUnit2017" },
            SupportedDiagnostics.Rules.Values.Where(rule => rule.OfferSdkFix).Select(rule => rule.Id).OrderBy(id => id).ToArray());
    }

    [Fact]
    public void DiagnosticLog_ProjectPathIsPassedAsSingleArgument()
    {
        const string path = "/repo with spaces/App.csproj";
        Assert.Contains(path, SdkDiagnostics.BuildArguments(path));
        Assert.Contains(path, SdkDiagnostics.FixArguments(path));
        Assert.Contains("xUnit1051", SdkDiagnostics.FixArguments(path));
        Assert.Contains("xUnit2017", SdkDiagnostics.FixArguments(path));
        Assert.DoesNotContain("CS8602", SdkDiagnostics.FixArguments(path));
    }
}
