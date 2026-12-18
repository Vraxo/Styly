namespace Styly.Tests.Cli;

public class DiagnosticCommandTests
{
    [Theory]
    [InlineData("warning NETSDK1236: Bundle excluded BuildHost runtime files", 1)]
    [InlineData("File.cs(2,3): warning CS8602: Possible null receiver", 1)]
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
            Assert.Equal(expected, result);
            Assert.Equal(text, await File.ReadAllTextAsync(log));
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
            Assert.Equal(0, await Styly.Cli.Program.Main(["check", "--log", log]));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task FixLog_IsRejectedWithoutModifyingTheLog()
    {
        string log = System.IO.Path.GetTempFileName();
        const string original = "warning CA1852: Seal A";
        try
        {
            await File.WriteAllTextAsync(log, original);
            Assert.Equal(2, await Styly.Cli.Program.Main(["fix", "--log", log]));
            Assert.Equal(original, await File.ReadAllTextAsync(log));
        }
        finally
        {
            File.Delete(log);
        }
    }
}
