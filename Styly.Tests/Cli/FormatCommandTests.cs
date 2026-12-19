using Styly.Core;

namespace Styly.Tests.Cli;

[Collection("CLI working directory")]
public sealed class FormatCommandTests
{
    [Fact]
    public async Task FormatCommand_FormatFileFormatsSingleFileWithoutProjectConfiguration()
    {
        string previousDirectory = Directory.GetCurrentDirectory();
        string directory = Path.Combine(Path.GetTempPath(), $"styly-format-file-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            Directory.SetCurrentDirectory(directory);
            const string original = "class Changed{}";
            await File.WriteAllTextAsync("Changed.cs", original, TestContext.Current.CancellationToken);

            (await Styly.Cli.Program.Main(["format-file", "Changed.cs"])).Should().Be(0);

            string formatted = await File.ReadAllTextAsync("Changed.cs", TestContext.Current.CancellationToken);
            formatted.Should().Be(CodeFormatter.Reformat(original, new FormatOptions()));
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
    }
}
