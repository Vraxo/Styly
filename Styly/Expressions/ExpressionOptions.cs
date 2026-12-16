namespace Styly.Expressions;

/// <summary>Conservative, opt-in expression simplifications.</summary>
public sealed class ExpressionOptions
{
    public bool PreferSimpleDefaultExpression { get; set; }
    public bool PreferNullPatternOverReferenceEquals { get; set; }
    public bool PreferSimplifiedBooleanExpressions { get; set; }
    public bool PreferNotPattern { get; set; }
}
