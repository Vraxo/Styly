namespace Styly.Whitespace;

public sealed class WhitespaceOptions
{
    public LineEndingStyle LineEndings { get; set; } = LineEndingStyle.FormatterDefault;
}

public enum LineEndingStyle
{
    FormatterDefault,
    Lf,
    Crlf
}
