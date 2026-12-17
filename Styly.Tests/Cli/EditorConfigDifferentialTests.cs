using System.Diagnostics;

namespace Styly.Tests.Cli;

/// <summary>Empirical, deliberately narrow comparisons; not a claim of parity.</summary>
public class EditorConfigDifferentialTests
{
    [Fact]
    public async Task ArrayCheckCorrespondsToIde0300NotFluentIde0305()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"styly-differential-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string config = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
            string configuration = Path.GetFileName(config);
            string framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
            string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string styly = Path.Combine(repository, "Styly", "bin", configuration, framework, "Styly.dll");
            Assert.True(File.Exists(styly), $"Styly executable not found: {styly}");
            string project = Path.Combine(directory, "fixture.csproj");
            string file = Path.Combine(directory, "C.cs");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><LangVersion>12</LangVersion></PropertyGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(directory, ".editorconfig"), "root = true\n" + await File.ReadAllTextAsync(Path.Combine(repository, ".editorconfig")));
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[checks]\nformatting = 'off'\nprefer_collection_expression = 'warning'\n");
            const string array = "class C { int[] value = new int[] { 1, 2 }; }";
            await File.WriteAllTextAsync(file, array);
            var restore = await Run(directory, "restore", project);
            Assert.True(restore.Code == 0, restore.Output);

            var sdkArray = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0300");
            Assert.NotEqual(0, sdkArray.Code);
            Assert.Contains("IDE0300", sdkArray.Output);
            var sdkFluent = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0305");
            Assert.True(sdkFluent.Code == 0, sdkFluent.Output);
            var native = await Run(directory, styly, "--project", project, "--check");
            Assert.NotEqual(0, native.Code);
            Assert.Contains("collection expression for this array", native.Output);
            Assert.Equal(array, await File.ReadAllTextAsync(file));

            await File.WriteAllTextAsync(file, "class C { int[] value = [1, 2]; }");
            var cleanSdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0300");
            Assert.True(cleanSdk.Code == 0, cleanSdk.Output);
            var cleanNative = await Run(directory, styly, "--project", project, "--check");
            Assert.True(cleanNative.Code == 0, cleanNative.Output);

            const string fluent = "using System.Collections.Generic; using System.Linq; class C { List<int> value = new[] { 1, 2 }.ToList(); }";
            await File.WriteAllTextAsync(file, fluent);
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[checks]\nformatting = 'off'\nprefer_collection_expression_for_array_to_list = 'warning'\n");
            var fluentSdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0305");
            Assert.NotEqual(0, fluentSdk.Code);
            Assert.Contains("IDE0305", fluentSdk.Output);
            var fluentNative = await Run(directory, styly, "--project", project, "--check");
            Assert.NotEqual(0, fluentNative.Code);
            Assert.Contains("array ToList chain", fluentNative.Output);
            Assert.Equal(fluent, await File.ReadAllTextAsync(file));
            await File.WriteAllTextAsync(file, "using System.Collections.Generic; class C { List<int> value = [1, 2]; }");
            var fixedSdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0305");
            Assert.True(fixedSdk.Code == 0, fixedSdk.Output);
            var fixedNative = await Run(directory, styly, "--project", project, "--check");
            Assert.True(fixedNative.Code == 0, fixedNative.Output);

            const string toArray = "using System.Collections.Generic; using System.Linq; class C { IReadOnlyList<int> M(IEnumerable<int> xs) { return xs.Where(x => x > 0).ToArray(); } }";
            await File.WriteAllTextAsync(file, toArray);
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[checks]\nformatting = 'off'\nprefer_collection_expression_for_enumerable_to_array_return = 'warning'\n");
            var arrayReturnSdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0305");
            Assert.NotEqual(0, arrayReturnSdk.Code);
            Assert.Contains("IDE0305", arrayReturnSdk.Output);
            var arrayReturnNative = await Run(directory, styly, "--project", project, "--check");
            Assert.NotEqual(0, arrayReturnNative.Code);
            Assert.Contains("Enumerable.ToArray return", arrayReturnNative.Output);
            Assert.Equal(toArray, await File.ReadAllTextAsync(file));

            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><LangVersion>11</LangVersion></PropertyGroup></Project>");
            await File.WriteAllTextAsync(file, array);
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[checks]\nformatting = 'off'\nprefer_collection_expression = 'warning'\n");
            var oldSdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0300");
            Assert.True(oldSdk.Code == 0, oldSdk.Output);
            var oldNative = await Run(directory, styly, "--project", project, "--check");
            Assert.True(oldNative.Code == 0, oldNative.Output);
            Assert.Equal(array, await File.ReadAllTextAsync(file));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task XunitSingleWhereAdvisoryAgreesWithAnalyzerOnOnePattern()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"styly-xunit-differential-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string configuration = Path.GetFileName(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..")));
            string framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
            string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string styly = Path.Combine(repository, "Styly", "bin", configuration, framework, "Styly.dll");
            string project = Path.Combine(directory, "fixture.csproj");
            string source = Path.Combine(directory, "C.cs");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup><ItemGroup><PackageReference Include=\"xunit.v3\" Version=\"3.2.2\" /></ItemGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(directory, ".editorconfig"), "root = true\n" + await File.ReadAllTextAsync(Path.Combine(repository, ".editorconfig")));
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[checks]\nformatting = 'off'\nprefer_xunit_single_predicate = 'warning'\n");
            const string input = "using System.Linq; using Xunit; class C { void M(int[] xs) { Assert.Single(xs.Where(x => x > 0)); } }";
            await File.WriteAllTextAsync(source, input);
            var restore = await Run(directory, "restore", project);
            Assert.True(restore.Code == 0, restore.Output);
            var sdk = await Run(directory, "format", "analyzers", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "xUnit2031");
            Assert.NotEqual(0, sdk.Code);
            Assert.Contains("xUnit2031", sdk.Output, StringComparison.OrdinalIgnoreCase);
            var native = await Run(directory, styly, "--project", project, "--check");
            Assert.NotEqual(0, native.Code);
            Assert.Contains("xUnit Assert.Single predicate", native.Output);
            Assert.Contains(source + "(", native.Output);
            Assert.DoesNotContain("\u001b[", native.Output.Split('\n').Single(line => line.Contains("xUnit Assert.Single predicate")));
            Assert.Equal(input, await File.ReadAllTextAsync(source));

            const string cancellation = "using System.IO; using System.Threading.Tasks; using Xunit; public class C { [Fact] public async Task Test() { await File.ReadAllTextAsync(\"test.txt\"); } }";
            await File.WriteAllTextAsync(source, cancellation);
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[checks]\nformatting = 'off'\nprefer_xunit_test_cancellation_token = 'warning'\n");
            var cancellationSdk = await Run(directory, "format", "analyzers", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "xUnit1051");
            Assert.NotEqual(0, cancellationSdk.Code);
            Assert.Contains("xUnit1051", cancellationSdk.Output, StringComparison.OrdinalIgnoreCase);
            var cancellationNative = await Run(directory, styly, "--project", project, "--check");
            Assert.NotEqual(0, cancellationNative.Code);
            Assert.Contains("test cancellation token", cancellationNative.Output);
            Assert.Equal(cancellation, await File.ReadAllTextAsync(source));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task VoidAndThrowMethodBodiesMatchSdkPreferenceInSelectedFixture()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"styly-bodies-differential-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string configuration = Path.GetFileName(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..")));
            string framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
            string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string styly = Path.Combine(repository, "Styly", "bin", configuration, framework, "Styly.dll");
            string project = Path.Combine(directory, "fixture.csproj");
            string source = Path.Combine(directory, "C.cs");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(directory, ".editorconfig"), "root = true\n" + await File.ReadAllTextAsync(Path.Combine(repository, ".editorconfig")));
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[format.expression_bodies]\nuse_block_methods = true\nuse_block_local_functions = true\nuse_block_constructors = true\nuse_block_operators = true\n");
            await File.WriteAllTextAsync(source, "using System; class C { int x; C() => throw new InvalidOperationException(); public static C operator +(C a, C b) => throw new InvalidOperationException(); public static explicit operator int(C a) => throw new InvalidOperationException(); void M() => x++; int N() => throw new InvalidOperationException(); void F() { void L() => M(); L(); } }");
            var restore = await Run(directory, "restore", project);
            Assert.True(restore.Code == 0, restore.Output);
            var formatted = await Run(directory, styly, "--project", project);
            Assert.True(formatted.Code == 0, formatted.Output);
            var sdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0022", "IDE0021", "IDE0023", "IDE0061");
            Assert.True(sdk.Code == 0, sdk.Output);
            var second = await Run(directory, styly, "--project", project, "--check");
            Assert.True(second.Code == 0, second.Output);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task EnumSwitchAdvisoriesAgreeWithSdkOnSelectedCases()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"styly-switch-differential-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string configuration = Path.GetFileName(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..")));
            string framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
            string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string styly = Path.Combine(repository, "Styly", "bin", configuration, framework, "Styly.dll");
            string project = Path.Combine(directory, "fixture.csproj");
            string source = Path.Combine(directory, "C.cs");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(directory, ".editorconfig"), "root = true\n" + await File.ReadAllTextAsync(Path.Combine(repository, ".editorconfig")));
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[checks]\nformatting = 'off'\nrequire_default_enum_switch_case = 'warning'\nmissing_enum_switch_expression_arms = 'warning'\n");
            const string input = "enum E { A, B } class C { void M(E e) { switch (e) { case E.A: break; case E.B: break; } } int N(E e) => e switch { E.A => 1, _ => 2 }; }";
            await File.WriteAllTextAsync(source, input);
            var restore = await Run(directory, "restore", project);
            Assert.True(restore.Code == 0, restore.Output);
            var sdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0010", "IDE0072");
            Assert.NotEqual(0, sdk.Code);
            Assert.Contains("IDE0010", sdk.Output);
            Assert.Contains("IDE0072", sdk.Output);
            var native = await Run(directory, styly, "--project", project, "--check");
            Assert.NotEqual(0, native.Code);
            Assert.Contains("default case to this enum switch", native.Output);
            Assert.Contains("missing enum switch expression arms", native.Output);
            Assert.Equal(input, await File.ReadAllTextAsync(source));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task MixedOperatorParenthesesMatchSdkOnSelectedCases()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"styly-parens-differential-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string configuration = Path.GetFileName(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..")));
            string framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
            string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string styly = Path.Combine(repository, "Styly", "bin", configuration, framework, "Styly.dll");
            string project = Path.Combine(directory, "fixture.csproj");
            string source = Path.Combine(directory, "C.cs");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(directory, ".editorconfig"), "root = true\n" + await File.ReadAllTextAsync(Path.Combine(repository, ".editorconfig")));
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[format.parentheses]\nadd_arithmetic_clarity = true\nadd_relational_clarity = true\nadd_other_binary_clarity = true\nremove_simple_operand_parentheses = true\n");
            await File.WriteAllTextAsync(source, "class C { bool M(int a, int b, int c, bool x, bool y, bool z) => a < b && b < c || x && y && z || a + b * c > 0; }");
            var restore = await Run(directory, "restore", project);
            Assert.True(restore.Code == 0, restore.Output);
            var formatted = await Run(directory, styly, "--project", project);
            Assert.True(formatted.Code == 0, formatted.Output);
            var sdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0047", "IDE0048");
            Assert.True(sdk.Code == 0, sdk.Output);
            var second = await Run(directory, styly, "--project", project, "--check");
            Assert.True(second.Code == 0, second.Output);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ReadonlyFieldSubsetAgreesWithSdkForSimpleReadAndWrite()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"styly-readonly-differential-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string configuration = Path.GetFileName(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..")));
            string framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
            string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string styly = Path.Combine(repository, "Styly", "bin", configuration, framework, "Styly.dll");
            string project = Path.Combine(directory, "fixture.csproj");
            string source = Path.Combine(directory, "C.cs");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(directory, ".editorconfig"), "root = true\n" + await File.ReadAllTextAsync(Path.Combine(repository, ".editorconfig")));
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[format.modifiers]\nprefer_readonly_unmodified_private_integer_fields = true\n");
            await File.WriteAllTextAsync(source, "class C { private int value = 42; public int Read() => value; }");
            var restore = await Run(directory, "restore", project);
            Assert.True(restore.Code == 0, restore.Output);
            var sdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0044");
            Assert.NotEqual(0, sdk.Code);
            Assert.Contains("IDE0044", sdk.Output);
            var check = await Run(directory, styly, "--project", project, "--check");
            Assert.NotEqual(0, check.Code);
            var format = await Run(directory, styly, "--project", project);
            Assert.True(format.Code == 0, format.Output);
            Assert.Contains("private readonly int value", await File.ReadAllTextAsync(source));
            var cleanSdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0044");
            Assert.True(cleanSdk.Code == 0, cleanSdk.Output);
            var cleanNative = await Run(directory, styly, "--project", project, "--check");
            Assert.True(cleanNative.Code == 0, cleanNative.Output);

            await File.WriteAllTextAsync(source, "class C { private int value = 42; public void Change() { value++; } }");
            var writtenSdk = await Run(directory, "format", "style", project, "--no-restore", "--verify-no-changes", "--severity", "info", "--diagnostics", "IDE0044");
            Assert.True(writtenSdk.Code == 0, writtenSdk.Output);
            var writtenNative = await Run(directory, styly, "--project", project);
            Assert.True(writtenNative.Code == 0, writtenNative.Output);
            Assert.DoesNotContain("readonly", await File.ReadAllTextAsync(source));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task<(int Code, string Output)> Run(string directory, params string[] arguments)
    {
        ProcessStartInfo info = new("dotnet") { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in arguments) info.ArgumentList.Add(argument);
        using Process process = Process.Start(info)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await stdout + await stderr);
    }
}
