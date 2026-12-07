using Styly.Core;
using Styly.Cli;

namespace Styly.Tests.Cli;

[CollectionDefinition("CLI working directory", DisableParallelization = true)]
public sealed class CliWorkingDirectoryCollection
{
}

[Collection("CLI working directory")]
public sealed class InitCommandTests
{
    [Fact]
    public async Task Init_CreatesDefaultConfiguration()
    {
        await InTemporaryDirectory(async () =>
        {
            int result = await Styly.Cli.Program.Main(["init"]);

            Assert.Equal(0, result);
            string toml = await File.ReadAllTextAsync(".styly.toml");
            Assert.NotEmpty(toml);
            Assert.Contains("make_static_when_possible", toml);
            Assert.Contains("[format.js_interop]", toml);
            Assert.Contains(Environment.NewLine + Environment.NewLine + "[format]", toml);
            Assert.NotNull(ConfigurationToml.Deserialize(toml));
        });
    }

    [Fact]
    public async Task Init_DoesNotOverwriteExistingConfiguration()
    {
        await InTemporaryDirectory(async () =>
        {
            const string original = "# Keep my settings\n";
            await File.WriteAllTextAsync(".styly.toml", original);

            int result = await Styly.Cli.Program.Main(["init"]);

            Assert.Equal(1, result);
            Assert.Equal(original, await File.ReadAllTextAsync(".styly.toml"));
        });
    }

    private static async Task InTemporaryDirectory(Func<Task> action)
    {
        string previous = Directory.GetCurrentDirectory();
        string temporary = Path.Combine(Path.GetTempPath(), $"styly-init-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporary);
        try
        {
            Directory.SetCurrentDirectory(temporary);
            await action();
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(temporary, recursive: true);
        }
    }
}
