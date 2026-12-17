using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Styly.Checks;
using Styly.Cli;

namespace Styly.Tests.Checks;

public class NativeChecksTests
{
    [Fact]
    public async Task ReportsEnabledChecksWithSeverityAndSkipsDisabledChecks()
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
        Assert.Contains(findings, f => f.Message.Contains("primary constructors") && f.Severity == CheckSeverity.Warning);
        Assert.Contains(findings, f => f.Message.Contains("dedicated System.Threading.Lock") && f.Severity == CheckSeverity.Suggestion);
        Assert.Contains(findings, f => f.Message.Contains("Invocation result") && f.Severity == CheckSeverity.Warning);
        Assert.Contains(findings, f => f.Message.Contains("collection expression"));
        Assert.Contains(findings, f => f.Message.Contains("auto-property"));
        Assert.Contains(findings, f => f.Message.Contains("conditional delegate"));
        Assert.Single(findings.Where(f => f.Message.Contains("parameter is unused") && f.Severity == CheckSeverity.Error));
        Assert.Empty(await Analyze(source, new CheckOptions()));
    }

    [Fact]
    public async Task DoesNotReportEscapingFieldsVoidCallsOrUsedParameters()
    {
        const string source = "using System; class C { private readonly object gate = new(); private int _field; public int P { get { return _field; } set { _field = value; } } void N() { lock (gate) {} Console.WriteLine(gate); Console.WriteLine(_field); Console.WriteLine(1); object x = new int[] { 1 }; } private static void M(int used) => Console.WriteLine(used); }";
        CheckOptions options = new() { PreferDedicatedLock = CheckSeverity.Warning, IgnoredInvocationResult = CheckSeverity.Warning, PreferCollectionExpression = CheckSeverity.Warning, PreferAutoProperty = CheckSeverity.Warning, UnusedPrivateStaticParameter = CheckSeverity.Warning };
        Assert.Empty(await Analyze(source, options));
    }

    [Fact]
    public async Task ReportsSimpleProgramEntryPointOnly()
    {
        CheckOptions options = new() { PreferTopLevelEntryPoint = CheckSeverity.Suggestion };
        var findings = await Analyze("class Program { static void Main() { System.Console.WriteLine(1); } }", options);
        Assert.Single(findings);
        Assert.Contains("top-level", findings[0].Message);
        Assert.Empty(await Analyze("class Program { static void Main() {} static int x; }", options));
    }

    [Fact]
    public async Task NamespaceFolderCheckUsesConfiguredRootAndSkipsInvalidPaths()
    {
        string baseDirectory = Path.Combine(Path.GetTempPath(), "styly-check-project");
        CheckOptions options = new() { NamespaceMatchesFolder = CheckSeverity.Suggestion, NamespaceFolderRoot = "Example" };
        var findings = await Analyze("namespace Wrong { class C {} }", options, Path.Combine(baseDirectory, "Services", "C.cs"), baseDirectory);
        Assert.Single(findings);
        Assert.Contains("Example.Services", findings[0].Message);
        Assert.Empty(await Analyze("namespace Example.Services { class C {} }", options, Path.Combine(baseDirectory, "Services", "C.cs"), baseDirectory));
        Assert.Empty(await Analyze("namespace Wrong { class C {} }", options, Path.Combine(baseDirectory, "bad-name", "C.cs"), baseDirectory));
        options.NamespaceFolderRoot = "";
        await Assert.ThrowsAsync<InvalidDataException>(() => Analyze("namespace Wrong { class C {} }", options, Path.Combine(baseDirectory, "Services", "C.cs"), baseDirectory));
    }

    [Fact]
    public async Task ReportsTupleDeconstructionLocalFunctionAndUtf8Candidates()
    {
        const string source = "using System; using System.Text; class C { void M() { var pair = (1, 2); int a = pair.Item1; int b = pair.Item2; Func<int> f = delegate { return 1; }; int result = f(); ReadOnlySpan<byte> bytes = Encoding.UTF8.GetBytes(\"hello\"); } }";
        CheckOptions options = new() { PreferDeconstructedTuple = CheckSeverity.Suggestion, PreferLocalFunction = CheckSeverity.Warning, PreferUtf8StringLiteral = CheckSeverity.Warning };
        var findings = await Analyze(source, options);
        Assert.Contains(findings, f => f.Message.Contains("deconstructing"));
        Assert.Contains(findings, f => f.Message.Contains("local function"));
        Assert.Contains(findings, f => f.Message.Contains("UTF-8 string literal"));
        Assert.Empty(await Analyze("using System.Text; class C { byte[] M() => Encoding.UTF8.GetBytes(\"hello\"); }", options));
    }

    [Fact]
    public async Task DeconstructionAdvisorySupportsAwaitedTupleAndOrdinaryArgumentReads()
    {
        const string prefix = "using System; using System.Threading.Tasks; class C { Task<(int Code, string Output)> Run() => Task.FromResult((1, \"ok\")); ";
        const string positive = prefix + "async Task M() { var result = await Run(); Console.WriteLine(result.Code); Console.WriteLine(result.Output); } }";
        CheckOptions options = new() { PreferDeconstructedTuple = CheckSeverity.Warning };
        Assert.Single(await Analyze(positive, options));
        Assert.Empty(await Analyze(positive, new CheckOptions()));
        Assert.Empty(await Analyze(prefix + "async Task M() { var result = await Run(); result.Code = 2; } }", options));
        Assert.Empty(await Analyze(prefix + "void N(ref int x) {} async Task M() { var result = await Run(); N(ref result.Code); } }", options));
        Assert.Empty(await Analyze(prefix + "async Task M() { var result = await Run(); Console.WriteLine(result); } }", options));
    }

    [Fact]
    public async Task CategoryOverridesApplyOnlyToIndividuallyEnabledChecks()
    {
        const string source = "using System.Collections.Generic; using System.Linq; class C { bool M(List<int> xs) => xs.Any(); }";
        CheckOptions o = new() { PreferCollectionCountOverAny = CheckSeverity.Suggestion };
        o.Categories.Default = CategorySeverity.Off;
        Assert.Empty(await Analyze(source, o));
        o.Categories.Performance = CategorySeverity.Warning;
        var finding = Assert.Single(await Analyze(source, o));
        Assert.Equal(CheckSeverity.Warning, finding.Severity);
        Assert.Equal(CheckCategory.Performance, finding.Category);
        o.PreferCollectionCountOverAny = CheckSeverity.Off;
        Assert.Empty(await Analyze(source, o));
        Assert.Equal(CheckSeverity.Off, o.Categories.Apply(CheckSeverity.Warning, CheckCategory.Style));
        Assert.Equal(CheckSeverity.Off, o.Categories.Apply(CheckSeverity.Warning, CheckCategory.Naming));
    }

    [Fact]
    public async Task ArrayToListCheckIsNarrowAndLanguageVersionAware()
    {
        const string input = "using System.Linq; using System.Collections.Generic; class C { List<int> a = new[] { 1, 2 }.ToList(); void M() { var b = new[] { 1 }.ToList(); } }";
        CheckOptions options = new() { PreferCollectionExpressionForArrayToList = CheckSeverity.Warning };
        var finding = Assert.Single(await Analyze(input, options));
        Assert.Contains("array ToList chain", finding.Message);
        Assert.Empty(await Analyze(input, options, languageVersion: LanguageVersion.CSharp11));
        Assert.Empty(await Analyze("using System.Linq; using System.Collections.Generic; class C { List<string> x = new[] { \"a\" }.ToList(); }", options));
        Assert.Empty(await Analyze("using System.Collections.Generic; class C { List<int> x = new Custom().ToList(); } class Custom { public List<int> ToList() => new List<int>(); }", options));
        Assert.Empty(await Analyze(input, new CheckOptions()));
    }

    [Fact]
    public async Task GenericExceptionAdvisoryIsBoundAndOptIn()
    {
        const string source = "using System; class C { void A() { throw new Exception(); } object B() => null ?? throw new System.Exception(); void D() { throw new InvalidOperationException(); } }";
        CheckOptions options = new() { AvoidThrowingSystemException = CheckSeverity.Warning };
        Assert.Equal(2, (await Analyze(source, options)).Count);
        Assert.Empty(await Analyze(source, new CheckOptions()));
        Assert.Empty(await Analyze("class Exception : System.Exception {} class C { void M() { throw new Exception(); } }", options));
        Assert.Empty(await Analyze("using System; class C { void M(Exception e) { throw e; } }", options));
        var config = ConfigurationToml.Deserialize("[checks]\navoid_throwing_system_exception = 'warning'");
        Assert.True(config.Checks.HasNativeChecks());
        Assert.Equal(CheckSeverity.Warning, config.Checks.AvoidThrowingSystemException);
    }

    [Fact]
    public async Task EnumSwitchAdvisoriesReportMissingNamedValuesWithoutFixing()
    {
        const string input = "enum E { A, B, Alias = B, C } class C { int M(E e) { switch (e) { case E.A: return 1; default: return 2; } } int N(E e) => e switch { E.A => 1, E.B => 2, _ => 3 }; }";
        CheckOptions options = new() { MissingEnumSwitchCases = CheckSeverity.Warning, MissingEnumSwitchExpressionArms = CheckSeverity.Suggestion };
        var findings = await Analyze(input, options);
        Assert.Equal(2, findings.Count);
        Assert.Contains(findings, f => f.Message.Contains("enum switch cases") && f.Severity == CheckSeverity.Warning);
        Assert.Contains(findings, f => f.Message.Contains("enum switch expression arms") && f.Severity == CheckSeverity.Suggestion);
        Assert.Empty(await Analyze(input, new CheckOptions()));
        Assert.Empty(await Analyze("enum E { A, B, Alias = B } class C { int M(E e) => e switch { E.A => 1, E.B => 2, _ => 3 }; }", options));
        Assert.Empty(await Analyze("[System.Flags] enum E { A = 1, B = 2 } class C { int M(E e) => e switch { E.A => 1, _ => 2 }; }", options));
        Assert.Empty(await Analyze("enum E { A, B } class C { int M(E e) => e switch { E.A when true => 1, _ => 2 }; }", options));
        var config = ConfigurationToml.Deserialize("[checks]\nmissing_enum_switch_cases = 'warning'\nmissing_enum_switch_expression_arms = 'suggestion'");
        Assert.True(config.Checks.HasNativeChecks());
        Assert.Equal(CheckSeverity.Warning, config.Checks.MissingEnumSwitchCases);
        Assert.Equal(CheckSeverity.Suggestion, config.Checks.MissingEnumSwitchExpressionArms);
    }

    [Fact]
    public async Task EnumSwitchDefaultAdvisoryIsSeparatelyConfigurable()
    {
        CheckOptions options = new() { RequireDefaultEnumSwitchCase = CheckSeverity.Warning };
        const string missing = "enum E { A, B } class C { void M(E e) { switch (e) { case E.A: break; case E.B: break; } } }";
        Assert.Contains("default case", Assert.Single(await Analyze(missing, options)).Message);
        Assert.Empty(await Analyze(missing, new CheckOptions()));
        Assert.Empty(await Analyze("enum E { A, B } class C { void M(E e) { switch (e) { case E.A: break; default: break; } } }", options));
        Assert.Empty(await Analyze("class C { void M(int e) { switch (e) { case 1: break; } } }", options));
        Assert.Equal(CheckSeverity.Warning, ConfigurationToml.Deserialize("[checks]\nrequire_default_enum_switch_case = 'warning'").Checks.RequireDefaultEnumSwitchCase);
    }

    [Fact]
    public async Task XunitCancellationCheckRequiresBoundTestAndOmittedOptionalToken()
    {
        const string prefix = "using System.Threading; using System.Threading.Tasks; using Xunit; class C { static Task Work(CancellationToken token = default) => Task.CompletedTask; ";
        const string positive = prefix + "[Fact] async Task Test() { await Work(); } }";
        CheckOptions options = new() { PreferXunitTestCancellationToken = CheckSeverity.Warning };
        Assert.True(options.HasNativeChecks());
        Assert.Contains("test cancellation token", Assert.Single(await Analyze(positive, options)).Message);
        Assert.Empty(await Analyze(positive, new CheckOptions()));
        Assert.Empty(await Analyze(prefix + "[Fact] async Task Test() { await Work(CancellationToken.None); } }", options));
        Assert.Empty(await Analyze(prefix + "async Task Test() { await Work(); } }", options));
        Assert.Empty(await Analyze(prefix + "[Fact] async Task Test() { System.Func<Task> f = async () => await Work(); await f(); } }", options));
        Assert.Empty(await Analyze("using System.Threading; using System.Threading.Tasks; namespace Xunit { class FactAttribute : System.Attribute {} } class C { static Task Work(CancellationToken token = default) => Task.CompletedTask; [Xunit.Fact] async Task Test() { await Work(); } }", options));
        var configured = ConfigurationToml.Deserialize("[checks]\nprefer_xunit_test_cancellation_token = 'warning'");
        Assert.True(configured.Checks.HasNativeChecks());
        Assert.Equal(CheckSeverity.Warning, configured.Checks.PreferXunitTestCancellationToken);
    }

    [Fact]
    public async Task XunitSinglePredicateCheckRequiresBoundXunitAndNonIndexedLinqWhere()
    {
        const string input = "using System.Linq; using Xunit; class C { void M(int[] xs) { Assert.Single(xs.Where(x => x > 0)); } }";
        CheckOptions options = new() { PreferXunitSinglePredicate = CheckSeverity.Warning };
        Assert.True(options.HasNativeChecks());
        Assert.Contains("xUnit Assert.Single predicate", Assert.Single(await Analyze(input, options)).Message);
        Assert.Empty(await Analyze(input, new CheckOptions()));
        Assert.Empty(await Analyze("using System.Linq; using Xunit; class C { void M(int[] xs) { Assert.Single(xs.Where((x, i) => x > i)); } }", options));
        Assert.Empty(await Analyze("using System.Linq; using System.Collections.Generic; namespace Xunit { public static class Assert { public static void Single<T>(IEnumerable<T> xs) {} } } class C { void M(int[] xs) { Xunit.Assert.Single(xs.Where(x => x > 0)); } }", options));
        Assert.Empty(await Analyze("using Xunit; class C { void M(int[] xs) { Assert.Single(xs); } }", options));
        var config = ConfigurationToml.Deserialize("[checks]\nprefer_xunit_single_predicate = 'warning'");
        Assert.True(config.Checks.HasNativeChecks());
        Assert.Equal(CheckSeverity.Warning, config.Checks.PreferXunitSinglePredicate);
    }

    [Fact]
    public async Task EnumerableToArrayReturnCheckIsOptInAndNarrow()
    {
        const string source = "using System.Collections.Generic; using System.Linq; class C { IReadOnlyList<int> M(IEnumerable<int> xs) { return xs.Where(x => x > 0).ToArray(); } }";
        CheckOptions options = new() { PreferCollectionExpressionForEnumerableToArrayReturn = CheckSeverity.Warning };
        Assert.True(options.HasNativeChecks());
        Assert.Contains("Enumerable.ToArray return", Assert.Single(await Analyze(source, options)).Message);
        const string multiline = "using System.Collections.Generic; using System.Linq; class C { IReadOnlyList<int> M(IEnumerable<int> xs) { return xs\n.Where(x => x > 0)\n.ToArray(); } }";
        Assert.Equal(3, Assert.Single(await Analyze(multiline, options)).Line);
        Assert.Empty(await Analyze(source, options, languageVersion: LanguageVersion.CSharp11));
        Assert.Empty(await Analyze(source, new CheckOptions()));
        Assert.Empty(await Analyze("using System.Linq; using System.Collections.Generic; class C { int[] M(IEnumerable<int> xs) { return xs.ToArray(); } }", options));
        Assert.Empty(await Analyze("using System.Collections.Generic; class C { IReadOnlyList<int> M(Custom xs) { return xs.ToArray(); } } class Custom { public int[] ToArray() => new int[0]; }", options));
        Assert.Empty(await Analyze("using System.Linq; using System.Collections.Generic; class C { IReadOnlyList<int> M(IEnumerable<int> xs) { var result = xs.ToArray(); return result; } }", options));
        var configured = ConfigurationToml.Deserialize("[checks]\nprefer_collection_expression_for_enumerable_to_array_return = 'warning'");
        Assert.True(configured.Checks.HasNativeChecks());
        Assert.Equal(CheckSeverity.Warning, configured.Checks.PreferCollectionExpressionForEnumerableToArrayReturn);
    }

    [Fact]
    public async Task ArrayCollectionCheckRequiresCSharp12()
    {
        const string input = "class C { int[] x = new int[] { 1 }; }";
        CheckOptions options = new() { PreferCollectionExpression = CheckSeverity.Warning };
        Assert.Single(await Analyze(input, options, languageVersion: LanguageVersion.CSharp12));
        Assert.Empty(await Analyze(input, options, languageVersion: LanguageVersion.CSharp11));
    }

    [Fact]
    public void ChecksRoundTripAndDefaultOffExceptFormatting()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.Equal(CheckSeverity.Warning, defaults.Checks.Formatting);
        Assert.False(defaults.Checks.HasNativeChecks());
        var config = ConfigurationToml.Deserialize("[checks]\nformatting = 'off'\nignored_invocation_result = 'warning'\nnamespace_matches_folder = 'suggestion'\nnamespace_folder_root = 'Example'");
        var fluent = ConfigurationToml.Deserialize("[checks]\nprefer_collection_expression_for_array_to_list = 'warning'");
        Assert.True(fluent.Checks.HasNativeChecks());
        Assert.Equal(CheckSeverity.Warning, fluent.Checks.PreferCollectionExpressionForArrayToList);
        Assert.Equal(CheckSeverity.Off, config.Checks.Formatting);
        Assert.Equal(CheckSeverity.Warning, config.Checks.IgnoredInvocationResult);
        Assert.Equal(CheckSeverity.Suggestion, config.Checks.NamespaceMatchesFolder);
        Assert.Equal("Example", config.Checks.NamespaceFolderRoot);
        var categories = ConfigurationToml.Deserialize("[checks.categories]\ndefault = 'warning'\nstyle = 'off'\nperformance = 'error'\nnaming = 'suggestion'").Checks.Categories;
        Assert.Equal(CategorySeverity.Warning, categories.Default);
        Assert.Equal(CategorySeverity.Off, categories.Style);
        Assert.Equal(CategorySeverity.Error, categories.Performance);
        Assert.Equal(CategorySeverity.Suggestion, categories.Naming);
    }

    private static async Task<IReadOnlyList<NativeFinding>> Analyze(string source, CheckOptions options, string? path = null, string? directory = null, LanguageVersion languageVersion = LanguageVersion.Default)
    {
        using AdhocWorkspace workspace = new();
        var refs = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator)
            .Append(typeof(Assert).Assembly.Location).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(p => MetadataReference.CreateFromFile(p));
        var project = workspace.AddProject("Test", LanguageNames.CSharp).WithMetadataReferences(refs)
            .WithParseOptions(new CSharpParseOptions(languageVersion));
        var document = project.AddDocument("Test.cs", source);
        var root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException();
        var model = await document.GetSemanticModelAsync() ?? throw new InvalidOperationException();
        return NativeChecks.Analyze(root, model, options, path ?? Path.Combine(Path.GetTempPath(), "Test.cs"), directory ?? Path.GetTempPath());
    }
}
