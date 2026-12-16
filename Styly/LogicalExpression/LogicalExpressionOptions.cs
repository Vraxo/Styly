namespace Styly.LogicalExpression;

public class LogicalExpressionOptions
{
    public OperatorPlacement OperatorPlacement { get; set; } = OperatorPlacement.BeginningOfLine;
    public LogicalExpressionStyle Style { get; set; } = LogicalExpressionStyle.Preserve;
}