namespace Styly.Whitespace;

public sealed class WhitespaceOptions
{
    public bool PreserveBlankLinesAfterConditionalTokens { get; set; }
    public bool PreserveBlankLinesAfterArrow { get; set; }
    public bool PreserveBlankLinesAfterConstructorColon { get; set; }
    public bool PreserveBlankLinesBetweenClosingBraces { get; set; }
    public bool PreserveBlankLinesAfterBlockStatements { get; set; }
    public bool PreserveAdjacentStatementAfterBlock { get; set; }
    public bool PreserveMultipleBlankLines { get; set; }
    public bool PreserveInlineIfInvocation { get; set; }
    public bool HasPreservation() => PreserveBlankLinesAfterConditionalTokens || PreserveBlankLinesAfterArrow ||
        PreserveBlankLinesAfterConstructorColon || PreserveBlankLinesBetweenClosingBraces ||
        PreserveBlankLinesAfterBlockStatements || PreserveAdjacentStatementAfterBlock || PreserveMultipleBlankLines || PreserveInlineIfInvocation;
    public bool CompactCollectionExpressionSpacing { get; set; }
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
