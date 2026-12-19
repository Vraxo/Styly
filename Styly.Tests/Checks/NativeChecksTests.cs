using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Styly.Checks;
using Styly.Cli;

namespace Styly.Tests.Checks;

public class NativeChecksTests
{
    [Fact]
    public async Task NativeChecks_ReportsEnabledChecksWithSeverityAndSkipsDisabledChecks()
    {
        const string source = "using System; class C(int x) { private readonly object gate = new(); private int _field; public int P { get { return _field; } set { _field = value; } } private static void M(int unused, int used) { Console.WriteLine(used); } void N(Action a) { lock (gate) { } if (a is not null) a(); int[] values = new int[] { 1, 2 }; Console.ReadLine(); } }";
        CheckOptions options = new()
        {
            AvoidPrimaryConstructors = CheckSeverity.Warning,
            PreferDedicatedLock = CheckSeverity.Suggestion,
            IgnoredInvocationResult = CheckSeverity.Warning,
            PreferCollectionExpression = CheckSeverity.Warning,
            PreferAutoProperty = CheckSeverity.Suggestion,
            PreferConditionalDelegateInvocation = CheckSeverity.Warning,
            UnusedPrivateStaticParameter = CheckSeverity.Error
        };
        var findings = await Analyze(source, options);
        findings.Should().Contain(f => f.Message.Contains("primary constructors") && f.Severity == CheckSeverity.Warning);
        findings.Should().Contain(f => f.Message.Contains("dedicated System.Threading.Lock") && f.Severity == CheckSeverity.Suggestion);
        findings.Should().Contain(f => f.Message.Contains("Invocation result") && f.Severity == CheckSeverity.Warning);
        findings.Should().Contain(f => f.Message.Contains("collection expression"));
        findings.Should().Contain(f => f.Message.Contains("auto-property"));
        findings.Should().Contain(f => f.Message.Contains("conditional delegate"));
        findings.Where(f => f.Message.Contains("parameter is unused") && f.Severity == CheckSeverity.Error).Should().ContainSingle();
        (await Analyze(source, new CheckOptions())).Should().BeEmpty();
    }

    [Fact]
    public async Task NativeChecks_DoesNotReportEscapingFieldsVoidCallsOrUsedParameters()
    {
        const string source = "using System; class C { private readonly object gate = new(); private int _field; public int P { get { return _field; } set { _field = value; } } void N() { lock (gate) {} Console.WriteLine(gate); Console.WriteLine(_field); Console.WriteLine(1); object x = new int[] { 1 }; } private static void M(int used) => Console.WriteLine(used); }";
        CheckOptions options = new() { PreferDedicatedLock = CheckSeverity.Warning, IgnoredInvocationResult = CheckSeverity.Warning, PreferCollectionExpression = CheckSeverity.Warning, PreferAutoProperty = CheckSeverity.Warning, UnusedPrivateStaticParameter = CheckSeverity.Warning };
        (await Analyze(source, options)).Should().BeEmpty();
    }

    [Fact]
    public async Task NativeChecks_ReportsSimpleProgramEntryPointOnly()
    {
        CheckOptions options = new() { PreferTopLevelEntryPoint = CheckSeverity.Suggestion };
        var findings = await Analyze("class Program { static void Main() { System.Console.WriteLine(1); } }", options);
        findings.Should().ContainSingle();
        findings[0].Message.Should().Contain("top-level");
        (await Analyze("class Program { static void Main() {} static int x; }", options)).Should().BeEmpty();
    }

    [Fact]
    public async Task NativeChecks_NamespaceFolderCheckUsesConfiguredRootAndSkipsInvalidPaths()
    {
        string baseDirectory = Path.Combine(Path.GetTempPath(), "styly-check-project");
        CheckOptions options = new() { NamespaceMatchesFolder = CheckSeverity.Suggestion, NamespaceFolderRoot = "Example" };
        var findings = await Analyze("namespace Wrong { class C {} }", options, Path.Combine(baseDirectory, "Services", "C.cs"), baseDirectory);
        findings.Should().ContainSingle();
        findings[0].Message.Should().Contain("Example.Services");
        (await Analyze("namespace Example.Services { class C {} }", options, Path.Combine(baseDirectory, "Services", "C.cs"), baseDirectory)).Should().BeEmpty();
        (await Analyze("namespace Wrong { class C {} }", options, Path.Combine(baseDirectory, "bad-name", "C.cs"), baseDirectory)).Should().BeEmpty();
        options.NamespaceFolderRoot = "";
        await ((Func<Task>)(() => Analyze("namespace Wrong { class C {} }", options, Path.Combine(baseDirectory, "Services", "C.cs"), baseDirectory))).Should().ThrowExactlyAsync<InvalidDataException>();
    }

    [Fact]
    public async Task NativeChecks_ReportsTupleDeconstructionLocalFunctionAndUtf8Candidates()
    {
        const string source = "using System; using System.Text; class C { void M() { var pair = (1, 2); int a = pair.Item1; int b = pair.Item2; Func<int> f = delegate { return 1; }; int result = f(); ReadOnlySpan<byte> bytes = Encoding.UTF8.GetBytes(\"hello\"); } }";
        CheckOptions options = new() { PreferDeconstructedTuple = CheckSeverity.Suggestion, PreferLocalFunction = CheckSeverity.Warning, PreferUtf8StringLiteral = CheckSeverity.Warning };
        var findings = await Analyze(source, options);
        findings.Should().Contain(f => f.Message.Contains("deconstructing"));
        findings.Should().Contain(f => f.Message.Contains("local function"));
        findings.Should().Contain(f => f.Message.Contains("UTF-8 string literal"));
        (await Analyze("using System.Text; class C { byte[] M() => Encoding.UTF8.GetBytes(\"hello\"); }", options)).Should().BeEmpty();
    }

    [Fact]
    public async Task NativeChecks_CategoryOverridesApplyOnlyToIndividuallyEnabledChecks()
    {
        const string source = "using System.Collections.Generic; using System.Linq; class C { bool M(List<int> xs) => xs.Any(); }";
        CheckOptions o = new() { PreferCollectionCountOverAny = CheckSeverity.Suggestion };
        o.Categories.Default = CategorySeverity.Off;
        (await Analyze(source, o)).Should().BeEmpty();
        o.Categories.Performance = CategorySeverity.Warning;
        var finding = (await Analyze(source, o)).Should().ContainSingle().Which;
        finding.Severity.Should().Be(CheckSeverity.Warning);
        finding.Category.Should().Be(CheckCategory.Performance);
        o.PreferCollectionCountOverAny = CheckSeverity.Off;
        (await Analyze(source, o)).Should().BeEmpty();
        o.Categories.Apply(CheckSeverity.Warning, CheckCategory.Style).Should().Be(CheckSeverity.Off);
        o.Categories.Apply(CheckSeverity.Warning, CheckCategory.Naming).Should().Be(CheckSeverity.Off);
    }

    [Fact]
    public void NativeChecks_ChecksRoundTripAndDefaultOffExceptFormatting()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Checks.Formatting.Should().Be(CheckSeverity.Warning);
        defaults.Checks.HasNativeChecks().Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[checks]\nformatting = 'off'\nignored_invocation_result = 'warning'\nnamespace_matches_folder = 'suggestion'\nnamespace_folder_root = 'Example'");
        config.Checks.Formatting.Should().Be(CheckSeverity.Off);
        config.Checks.IgnoredInvocationResult.Should().Be(CheckSeverity.Warning);
        config.Checks.NamespaceMatchesFolder.Should().Be(CheckSeverity.Suggestion);
        config.Checks.NamespaceFolderRoot.Should().Be("Example");
        var categories = ConfigurationToml.Deserialize("[checks.categories]\ndefault = 'warning'\nstyle = 'off'\nperformance = 'error'\nnaming = 'suggestion'").Checks.Categories;
        categories.Default.Should().Be(CategorySeverity.Warning);
        categories.Style.Should().Be(CategorySeverity.Off);
        categories.Performance.Should().Be(CategorySeverity.Error);
        categories.Naming.Should().Be(CategorySeverity.Suggestion);
    }

    private static async Task<IReadOnlyList<NativeFinding>> Analyze(string source, CheckOptions options, string? path = null, string? directory = null)
    {
        using AdhocWorkspace workspace = new();
        var refs = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator)
            .Where(File.Exists).Select(p => MetadataReference.CreateFromFile(p));
        var project = workspace.AddProject("Test", LanguageNames.CSharp).WithMetadataReferences(refs);
        var document = project.AddDocument("Test.cs", source);
        var root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException();
        var model = await document.GetSemanticModelAsync() ?? throw new InvalidOperationException();
        return NativeChecks.Analyze(root, model, options, path ?? Path.Combine(Path.GetTempPath(), "Test.cs"), directory ?? Path.GetTempPath());
    }
}
