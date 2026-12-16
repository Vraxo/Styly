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
    public LineEndingStyle LineEndings { get; set; } = LineEndingStyle.FormatterDefault;
}

public enum LineEndingStyle
{
    FormatterDefault,
    Lf,
    Crlf
}
