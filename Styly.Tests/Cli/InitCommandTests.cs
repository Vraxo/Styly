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

            result.Should().Be(0);
            string toml = await File.ReadAllTextAsync(".styly.toml");
            toml.Should().NotBeEmpty();
            toml.Should().Contain("make_static_when_possible");
            toml.Should().Contain("[format.js_interop]");
            toml.Should().Contain(Environment.NewLine + Environment.NewLine + "[format]");
            ConfigurationToml.Deserialize(toml).Should().NotBeNull();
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

            result.Should().Be(1);
            (await File.ReadAllTextAsync(".styly.toml")).Should().Be(original);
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
