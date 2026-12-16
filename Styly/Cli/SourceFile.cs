using System.Text;

namespace Styly.Cli;

internal static class SourceFile
{
    // Capture the detected encoding after reading and close the stream before
    // writing. StreamReader retains whether UTF-8/UTF-16 had a BOM.
    public static async Task<(string Text, Encoding Encoding)> ReadAsync(string path, CancellationToken cancellationToken)
    {
        using StreamReader reader = new(path, detectEncodingFromByteOrderMarks: true);
        string text = await reader.ReadToEndAsync(cancellationToken);
        return (text, reader.CurrentEncoding);
    }
}
