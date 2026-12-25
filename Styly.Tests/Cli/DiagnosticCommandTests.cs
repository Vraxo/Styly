namespace Styly.Tests.Cli;

public class DiagnosticCommandTests
{
    [Theory]
    [InlineData("warning NETSDK1236: Bundle excluded BuildHost runtime files", 1)]
    [InlineData("File.cs(2,3): warning CS8602: Possible null receiver", 1)]
    [InlineData("File.cs(592,72): warning xUnit1031: Do not use blocking task operations", 1)]
    [InlineData("File.cs(1498,28): warning xUnit1051: Calls to methods which accept CancellationToken should use TestContext.Current.CancellationToken", 1)]
    [InlineData("File.cs(46,9): warning xUnit2017: Do not use Assert.True() to check if a value exists in a collection. Use Assert.Contains instead.", 1)]
    [InlineData("Build succeeded. 0 Warning(s)", 0)]
    public async Task CheckLog_ReturnsSupportedDiagnosticStatus(string text, int expected)
    {
        string log = System.IO.Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(log, text);
            int result = await Styly.Cli.Program.Main(["check", "--log", log]);
            result.Should().Be(expected);
            (await File.ReadAllTextAsync(log)).Should().Be(text);
        }
        finally
        {
            File.Delete(log);
        }
    }

    [Fact]
    public async Task CheckLog_VerboseOptionIsAccepted()
    {
        string log = System.IO.Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(log, "warning xUnit1051: Use token");
            (await Styly.Cli.Program.Main(["check", "--log", log, "--verbose"])).Should().Be(1);
        }
        finally
        {
            File.Delete(log);
        }
    }

    [Fact]
    public async Task DiagnosticCommand_CheckLogLoadsNearestConfig()
    {
        string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        string nested = System.IO.Path.Combine(directory, "nested");
        Directory.CreateDirectory(nested);
        try
        {
            await File.WriteAllTextAsync(System.IO.Path.Combine(directory, ".styly.toml"),
                "[diagnostics.testing]\nuse_test_cancellation_token = 'off'");
            string log = System.IO.Path.Combine(nested, "build.log");
            await File.WriteAllTextAsync(log, "warning xUnit1051: Use token");
            (await Styly.Cli.Program.Main(["check", "--log", log])).Should().Be(0);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("CS8602")]
    [InlineData("NOPE9999")]
    public async Task FixOnly_UnknownOrNonFixableRuleIsRejectedBeforeAnyBuild(string ruleId)
    {
        string project = System.IO.Path.GetTempFileName();
        try
        {
            (await Styly.Cli.Program.Main(["fix", project, "--only", ruleId])).Should().Be(2);
        }
        finally
        {
            File.Delete(project);
        }
    }

    [Fact]
    public async Task FixOnly_IsRejectedForCheckWithoutModifyingTheLog()
    {
        string log = System.IO.Path.GetTempFileName();
        const string original = "warning xUnit1051: Use token";
        try
        {
            await File.WriteAllTextAsync(log, original);
            (await Styly.Cli.Program.Main(["check", "--log", log, "--only", "xUnit1051"])).Should().Be(2);
            (await File.ReadAllTextAsync(log)).Should().Be(original);
        }
        finally
        {
            File.Delete(log);
        }
    }

    [Fact]
    public async Task FixInclude_MissingFileIsRejectedBeforeAnyBuild()
    {
        string project = System.IO.Path.GetTempFileName();
        try
        {
            string missing = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString(), "Missing.cs");
            (await Styly.Cli.Program.Main(["fix", project, "--only", "xUnit1051", "--include", missing])).Should().Be(2);
        }
        finally
        {
            File.Delete(project);
        }
    }

    // MemberData rather than InlineData: an InlineData argument must be an
    // array creation of the attribute parameter type (object[]), so passing
    // a string[] for the args case is CS0182 however it is spelled.
    public static IEnumerable<object[]> OnlyOrIncludeWithoutFixCases()
    {
        yield return new object[] { new string[] { "--only", "xUnit1051" } };
        yield return new object[] { new string[] { "--include", "Foo.cs" } };
        yield return new object[] { new string[] { "--only=xUnit1051" } };
        yield return new object[] { new string[] { "format", "--only", "xUnit1051" } };
    }

    [Theory]
    [MemberData(nameof(OnlyOrIncludeWithoutFixCases))]
    public async Task Main_WithoutFixSubcommand_RejectsOnlyAndInclude(string[] args)
    {
        // Regression: bare `styly --only xUnit1051` (no `fix`) used to fall
        // through to the default `format` command and reformat the whole
        // tree. It must fail fast with exit code 2 and touch nothing; the
        // correct form is `styly fix --only xUnit1051` (path defaults to ".").
        (await Styly.Cli.Program.Main(args)).Should().Be(2);
    }

    [Fact]
    public async Task FixLog_IsRejectedWithoutModifyingTheLog()
    {
        string log = System.IO.Path.GetTempFileName();
        const string original = "warning CA1852: Seal A";
        try
        {
            await File.WriteAllTextAsync(log, original);
            (await Styly.Cli.Program.Main(["fix", "--log", log])).Should().Be(2);
            (await File.ReadAllTextAsync(log)).Should().Be(original);
        }
        finally
        {
            File.Delete(log);
        }
    }
}
