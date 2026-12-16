using System.Text;

namespace Styly.Cli;

internal static class SourceFile
{
    // Capture the detected encoding after reading and close the stream before
    // writing. Start with BOM-less UTF-8; BOM detection switches to a
    // preamble-emitting encoding when the file contains one.
    public static async Task<(string Text, Encoding Encoding)> ReadAsync(string path, CancellationToken cancellationToken)
    {
        using StreamReader reader = new(path, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true);
        string text = await reader.ReadToEndAsync(cancellationToken);
        return (text, reader.CurrentEncoding);
    }
}
