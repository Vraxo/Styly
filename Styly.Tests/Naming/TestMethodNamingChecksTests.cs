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

        findings.Count.Should().Be(2);
        findings.Should().Contain(finding => finding.Name == "CreateWithValidRequest");
        findings.Should().Contain(finding => finding.Name == "UpdateWithValidRequest");
        findings.Should().AllSatisfy(finding =>
        {
            finding.Severity.Should().Be(NamingSeverity.Error);
            finding.Message.Should().Contain("[UnitOfWork]_[ExpectedResult]");
            finding.Message.Should().Contain("[UnitOfWork]_[Scenario]_[ExpectedResult]");
            (finding.Line > 0).Should().BeTrue();
            (finding.Column > 0).Should().BeTrue();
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

        NamingFinding finding = findings.Should().ContainSingle().Which;
        finding.Name.Should().Be(name);
        finding.Severity.Should().Be(NamingSeverity.Warning);
    }

    [Fact]
    public void Analyze_WithoutEnabledRule_DoesNotReport()
    {
        const string source = "class C { [Fact] public void invalid_name() { } }";

        NamingChecks.Analyze(CSharpSyntaxTree.ParseText(source).GetRoot(), new NamingOptions()).Should().BeEmpty();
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

        findings.Should().NotContain(finding => finding.Name == "Valid_Name_Result");
        NamingFinding testFinding = findings.Where(finding => finding.Name == "invalid").Should().ContainSingle().Which;
        testFinding.Severity.Should().Be(NamingSeverity.Warning);
        testFinding.Message.Should().Contain("Test method name");
        findings.Count(finding => finding.Name == "invalid_helper").Should().Be(2);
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

        findings.Should().ContainSingle();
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

        findings.Should().BeEmpty();
    }

    [Fact]
    public void Options_WithDefaultAndConfiguredValues_RoundTripThroughToml()
    {
        string serializedDefaults = ConfigurationToml.SerializeDefault();
        var defaults = ConfigurationToml.Deserialize(serializedDefaults);
        defaults.Naming.TestMethods.Severity.Should().Be(NamingSeverity.Off);
        defaults.Naming.TestMethods.Style.Should().Be(TestMethodNamingStyle.UnitOfWorkScenarioExpectedResult);
        defaults.Naming.HasEnabledRules().Should().BeFalse();
        serializedDefaults.Should().Contain("[naming.test_methods]");

        var configured = ConfigurationToml.Deserialize("[naming.test_methods]\nseverity = 'error'");
        configured.Naming.TestMethods.Severity.Should().Be(NamingSeverity.Error);
        configured.Naming.HasEnabledRules().Should().BeTrue();
        configured.Naming.TestMethods.Style.Should().Be(TestMethodNamingStyle.UnitOfWorkScenarioExpectedResult);

        var explicitStyle = ConfigurationToml.Deserialize(
            "[naming.test_methods]\nseverity = 'suggestion'\nstyle = 'unit_of_work_scenario_expected_result'");
        explicitStyle.Naming.TestMethods.Severity.Should().Be(NamingSeverity.Suggestion);
        explicitStyle.Naming.TestMethods.Style.Should().Be(TestMethodNamingStyle.UnitOfWorkScenarioExpectedResult);
        ((Action)(() => ConfigurationToml.Deserialize("[naming.test_methods]\nstyle = 'unknown'"))).Should().ThrowExactly<InvalidDataException>();
    }

    [Fact]
    public void Analyze_WithInvalidStyle_Throws()
    {
        NamingOptions options = new();
        options.TestMethods.Severity = NamingSeverity.Warning;
        options.TestMethods.Style = (TestMethodNamingStyle)42;

        ((Action)(() => NamingChecks.Analyze(
            CSharpSyntaxTree.ParseText("class C { }").GetRoot(), options))).Should().ThrowExactly<InvalidDataException>();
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
