namespace Styly.Expressions;

/// <summary>Conservative, opt-in expression simplifications.</summary>
public sealed class ExpressionOptions
{
    public bool PreferNullCheckOverObjectTypeCheck { get; set; }
    public bool PreferIfOverBooleanConditionalReturn { get; set; }
    public bool PreferStaticLiteralLocalFunctions { get; set; }
    public bool PreferStaticLiteralLambdas { get; set; }
    public bool PreferCoalesceForNullParameter { get; set; }
    public bool PreferUnboundGenericInNameof { get; set; }
    public bool PreferExtendedPropertyPattern { get; set; }
    public bool PreferSimplifiedInterpolation { get; set; }
    public bool PreferImplicitLambdaParameters { get; set; }
    public bool PreferSimpleUsingStatement { get; set; }
    public bool PreferSimpleDefaultExpression { get; set; }
    public bool PreferNullPatternOverReferenceEquals { get; set; }
    public bool PreferSimplifiedBooleanExpressions { get; set; }
    public bool PreferNotPattern { get; set; }
    public bool PreferTargetTypedNew { get; set; }
    public bool PreferCompoundAssignment { get; set; }
    public bool PreferInferredTupleNames { get; set; }
    public bool PreferInferredAnonymousTypeMemberNames { get; set; }
}
