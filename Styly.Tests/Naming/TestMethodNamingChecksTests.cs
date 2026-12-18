using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Styly.Cli;
using Styly.Naming;

namespace Styly.Tests.Naming;

public sealed class TestMethodNamingChecksTests
{
    [Fact]
    public void Analyze_WithValidTestNames_ReportsOnlyInvalidMethods()
    {
        const string source = """
            using Xunit;
            public class WidgetTests
            {
                [Fact]
                public void Create_WithValidRequest_ReturnsCreated() { }
                [Theory]
                public void Update_WithValidRequest_ReturnsUpdated() { }
                [Fact]
                public void Delete_ReturnsNoContent() { }
                [Fact]
                public void CreateWithValidRequest() { }
                [Theory]
                public void UpdateWithValidRequest() { }
                public void HelperWithAnyName() { }
            }
            """;
        NamingOptions options = new();
        options.TestMethods.Severity = NamingSeverity.Error;

        var findings = NamingChecks.Analyze(CSharpSyntaxTree.ParseText(source).GetRoot(), options);

        Assert.Equal(2, findings.Count);
        Assert.Contains(findings, finding => finding.Name == "CreateWithValidRequest");
        Assert.Contains(findings, finding => finding.Name == "UpdateWithValidRequest");
        Assert.All(findings, finding =>
        {
            Assert.Equal(NamingSeverity.Error, finding.Severity);
            Assert.Contains("[UnitOfWork]_[ExpectedResult]", finding.Message);
            Assert.Contains("[UnitOfWork]_[Scenario]_[ExpectedResult]", finding.Message);
            Assert.True(finding.Line > 0);
            Assert.True(finding.Column > 0);
        });
    }

    [Theory]
    [InlineData("Create")]
    [InlineData("Create_WithRequest_Returns_TooMany")]
    [InlineData("Create__Returns")]
    [InlineData("create_Returns")]
    [InlineData("create_WithRequest_Returns")]
    [InlineData("Create_WithRequest_returns")]
    public void Analyze_WithInvalidName_ReportsFinding(string name)
    {
        string source = $"class C {{ [Fact] public void {name}() {{ }} }}";
        NamingOptions options = new();
        options.TestMethods.Severity = NamingSeverity.Warning;

        var findings = NamingChecks.Analyze(CSharpSyntaxTree.ParseText(source).GetRoot(), options);

        NamingFinding finding = Assert.Single(findings);
        Assert.Equal(name, finding.Name);
        Assert.Equal(NamingSeverity.Warning, finding.Severity);
    }

    [Fact]
    public void Analyze_WithoutEnabledRule_DoesNotReport()
    {
        const string source = "class C { [Fact] public void invalid_name() { } }";

        Assert.Empty(NamingChecks.Analyze(CSharpSyntaxTree.ParseText(source).GetRoot(), new NamingOptions()));
    }

    [Fact]
    public void Analyze_WithGenericMemberRules_UsesTestRulePrecedence()
    {
        const string source = """
            class C
            {
                [Fact] public void Valid_Name_Result() { }
                [Fact] public void invalid() { }
                public void invalid_helper() { }
            }
            """;
        NamingOptions options = new() { CheckMembersPascalCase = true };
        options.Members.Severity = NamingSeverity.Error;
        options.TestMethods.Severity = NamingSeverity.Warning;

        var findings = NamingChecks.Analyze(CSharpSyntaxTree.ParseText(source).GetRoot(), options);

        Assert.DoesNotContain(findings, finding => finding.Name == "Valid_Name_Result");
        NamingFinding testFinding = Assert.Single(findings.Where(finding => finding.Name == "invalid"));
        Assert.Equal(NamingSeverity.Warning, testFinding.Severity);
        Assert.Contains("Test method name", testFinding.Message);
        Assert.Equal(2, findings.Count(finding => finding.Name == "invalid_helper"));
    }

    [Fact]
    public async Task Analyze_WithSemanticAttributes_RecognizesDerivedXunitAttributes()
    {
        const string source = """
            namespace Xunit
            {
                public class FactAttribute : System.Attribute { }
            }
            public class CustomFactAttribute : Xunit.FactAttribute { }
            public class C
            {
                [CustomFact]
                public void invalid_name() { }
            }
            """;
        NamingOptions options = new();
        options.TestMethods.Severity = NamingSeverity.Warning;

        var findings = await AnalyzeSemantic(source, options);

        Assert.Single(findings);
    }

    [Fact]
    public async Task Analyze_WithResolvedNonXunitAttribute_DoesNotUseSyntaxFallback()
    {
        const string source = """
            namespace Other
            {
                public class FactAttribute : System.Attribute { }
            }
            public class C
            {
                [Other.Fact]
                public void invalid_name() { }
            }
            """;
        NamingOptions options = new();
        options.TestMethods.Severity = NamingSeverity.Warning;

        var findings = await AnalyzeSemantic(source, options);

        Assert.Empty(findings);
    }

    [Fact]
    public void Options_WithDefaultAndConfiguredValues_RoundTripThroughToml()
    {
        string serializedDefaults = ConfigurationToml.SerializeDefault();
        var defaults = ConfigurationToml.Deserialize(serializedDefaults);
        Assert.Equal(NamingSeverity.Off, defaults.Naming.TestMethods.Severity);
        Assert.Equal(TestMethodNamingStyle.UnitOfWorkScenarioExpectedResult, defaults.Naming.TestMethods.Style);
        Assert.False(defaults.Naming.HasEnabledRules());
        Assert.Contains("[naming.test_methods]", serializedDefaults);

        var configured = ConfigurationToml.Deserialize("[naming.test_methods]\nseverity = 'error'");
        Assert.Equal(NamingSeverity.Error, configured.Naming.TestMethods.Severity);
        Assert.True(configured.Naming.HasEnabledRules());
        Assert.Equal(TestMethodNamingStyle.UnitOfWorkScenarioExpectedResult, configured.Naming.TestMethods.Style);

        var explicitStyle = ConfigurationToml.Deserialize(
            "[naming.test_methods]\nseverity = 'suggestion'\nstyle = 'unit_of_work_scenario_expected_result'");
        Assert.Equal(NamingSeverity.Suggestion, explicitStyle.Naming.TestMethods.Severity);
        Assert.Equal(TestMethodNamingStyle.UnitOfWorkScenarioExpectedResult, explicitStyle.Naming.TestMethods.Style);
        Assert.Throws<InvalidDataException>(() => ConfigurationToml.Deserialize("[naming.test_methods]\nstyle = 'unknown'"));
    }

    [Fact]
    public void Analyze_WithInvalidStyle_Throws()
    {
        NamingOptions options = new();
        options.TestMethods.Severity = NamingSeverity.Warning;
        options.TestMethods.Style = (TestMethodNamingStyle)42;

        Assert.Throws<InvalidDataException>(() => NamingChecks.Analyze(
            CSharpSyntaxTree.ParseText("class C { }").GetRoot(), options));
    }

    private static async Task<IReadOnlyList<NamingFinding>> AnalyzeSemantic(string source, NamingOptions options)
    {
        using AdhocWorkspace workspace = new();
        IEnumerable<PortableExecutableReference> references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "")
            .Split(Path.PathSeparator)
            .Where(File.Exists)
            .Select(path => MetadataReference.CreateFromFile(path));
        Project project = workspace.AddProject("Test", LanguageNames.CSharp).WithMetadataReferences(references);
        Document document = project.AddDocument("Test.cs", source);
        SyntaxNode root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException();
        SemanticModel model = await document.GetSemanticModelAsync() ?? throw new InvalidOperationException();
        return NamingChecks.Analyze(root, options, model);
    }
}
