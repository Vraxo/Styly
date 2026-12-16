namespace Styly.ExpressionBodies;

/// <summary>Opt-in, conservative conversions between expression and block bodies.</summary>
public sealed class ExpressionBodyOptions
{
    public bool UseBlockMethods { get; set; }
    public bool UseBlockConstructors { get; set; }
    public bool UseBlockOperators { get; set; }
    public bool UseBlockLocalFunctions { get; set; }
    public bool UseExpressionProperties { get; set; }
    public bool UseExpressionIndexers { get; set; }
    public bool UseExpressionAccessors { get; set; }
    public bool PreferSimplePropertyAccessors { get; set; }
    public bool UseExpressionLambdas { get; set; }
}
