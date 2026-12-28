namespace Styly.Whitespace;

public sealed class WhitespacePreservationOptions
{
    public bool AfterConditionalTokens { get; set; }
    public bool AfterArrow { get; set; }
    public bool AfterConstructorColon { get; set; }
    public bool BetweenClosingBraces { get; set; }
    public bool AfterBlockStatements { get; set; }
    public bool AdjacentStatementAfterBlock { get; set; }
    public bool MultipleBlankLines { get; set; }
    public bool InlineIfInvocation { get; set; }

    public bool HasAny()
    {
        return AfterConditionalTokens || AfterArrow || AfterConstructorColon ||
        BetweenClosingBraces || AfterBlockStatements || AdjacentStatementAfterBlock ||
        MultipleBlankLines || InlineIfInvocation;
    }
}
