namespace Styly.Expressions;

/// <summary>Conservative, opt-in expression simplifications.</summary>
public sealed class ExpressionOptions
{
    public bool PreferIsPatternOverStringCast { get; set; }
    public bool PreferIsPatternOverStringAsNullCheck { get; set; }
    public bool PreferIntegerFieldObjectInitializer { get; set; }
    public bool PreferListIntegerCollectionInitializer { get; set; }
    public bool PreferIntegerOrPattern { get; set; }
    public bool PreferStaticMethodGroup { get; set; }
    public bool PreferTupleSwapForIntegers { get; set; }
    public bool PreferInlineIntegerOutVariable { get; set; }
    public bool PreferIntegerSwitchExpression { get; set; }
    public bool PreferIfOverBooleanConditionalAssignment { get; set; }
    public bool PreferExplicitTupleElementNames { get; set; }
    public bool DiscardUnusedInvocationResults { get; set; }
    public bool DiscardUnreadLocalAssignments { get; set; }
    public bool PreferNullConditionalForStringLength { get; set; }
    public bool PreferIndexForLastStringCharacter { get; set; }
    public bool PreferRangeForLiteralSubstring { get; set; }
    public bool PreferThrowExpressionForLiteralReturn { get; set; }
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
