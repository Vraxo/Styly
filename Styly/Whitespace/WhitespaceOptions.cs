namespace Styly.Whitespace;

public sealed class WhitespaceOptions
{
    public WhitespacePreservationOptions Preservation { get; set; } = new();
    public int IndentSize { get; set; } = 4;
    public int TabWidth { get; set; } = 4;
    public IndentationMode IndentStyle { get; set; } = IndentationMode.Spaces;
    public LineEndingStyle LineEndings { get; set; } = LineEndingStyle.FormatterDefault;
}

public enum IndentationMode { Spaces, Tabs }

public enum LineEndingStyle
{
    FormatterDefault,
    Lf,
    Crlf
}
