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

            Assert.Equal(0, await Styly.Cli.Program.Main(["format-file", "Changed.cs"]));

            string formatted = await File.ReadAllTextAsync("Changed.cs", TestContext.Current.CancellationToken);
            Assert.Equal(CodeFormatter.Reformat(original, new FormatOptions()), formatted);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
    }
}
