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
    [InlineData("NETSDK1236")]
    public void RecognizesSupportedDiagnostic(string id)
    {
        string log = $"Warning: C:\\repo\\File.cs(10,2): warning {id}: Example [App.csproj]";
        DiagnosticFinding finding = Assert.Single(DiagnosticLog.Parse(log));
        Assert.Equal(id, finding.Id);
        Assert.False(string.IsNullOrWhiteSpace(SupportedDiagnostics.Rules[id].Guidance));
    }

    [Fact]
    public void DeduplicatesBuildSummaryButKeepsDifferentFiles()
    {
        const string line = "a.cs(1,2): warning CA1852: Seal A [App.csproj]";
        string log = $"{line}\n{line}\nb.cs(1,2): warning CA1852: Seal A [App.csproj]";
        Assert.Equal(2, DiagnosticLog.Parse(log).Count);
    }

    [Fact]
    public void IgnoresUnsupportedWarningsAndIncidentalIds()
    {
        Assert.Empty(DiagnosticLog.Parse("warning CS0168: unused variable\nDocumentation mentions CA1852."));
    }

    [Fact]
    public void RecognizesWarningsAsErrorsAndCaseInsensitiveIds()
    {
        Assert.Equal("CA1852", Assert.Single(DiagnosticLog.Parse("error ca1852: Seal A")).Id);
    }

    private static readonly string[] expected = new[] { "CA1852", "CA1859" };

    [Fact]
    public void OnlyConservativeSdkFixesAreOffered()
    {
        Assert.Equal(expected,
            SupportedDiagnostics.Rules.Values.Where(rule => rule.OfferSdkFix).Select(rule => rule.Id).OrderBy(id => id).ToArray());
    }

    [Fact]
    public void ProjectPathIsPassedAsSingleArgument()
    {
        const string path = "/repo with spaces/App.csproj";
        Assert.Contains(path, SdkDiagnostics.BuildArguments(path));
        Assert.Contains(path, SdkDiagnostics.FixArguments(path));
        Assert.DoesNotContain("CS8602", SdkDiagnostics.FixArguments(path));
    }
}
