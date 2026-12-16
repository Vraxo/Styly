using Styly.CallChain;
using Styly.Collections;
using Styly.ControlFlow;
using Styly.Expressions;
using Styly.ExpressionBodies;
using Styly.Parentheses;
using Styly.Initializer;
using Styly.JsInterop;
using Styly.LogicalExpression;
using Styly.Modifier;
using Styly.Namespace;
using Styly.Optimization;
using Styly.RawStrings;
using Styly.Qualification;
using Styly.PredefinedTypes;
using Styly.RecordParameters;
using Styly.Spacing;
using Styly.Ternary;
using Styly.Usings;
using Styly.Variables;
using Styly.Whitespace;
namespace Styly.Core;

public class FormatOptions
{
    public NamespaceFormat Namespace { get; set; } = NamespaceFormat.File;
    public UsingsOptions Usings { get; set; } = new();
    public VariablesOptions? Variables { get; set; }
    public CollectionsOptions? Collections { get; set; }
    public InitializerOptions Initializers { get; set; } = new();
    public PredefinedTypeOptions PredefinedTypes { get; set; } = new();
    public QualificationOptions Qualification { get; set; } = new();
    public ExpressionBodyOptions ExpressionBodies { get; set; } = new();
    public ParenthesesOptions Parentheses { get; set; } = new();
    public ExpressionOptions Expressions { get; set; } = new();
    public WhitespaceOptions Whitespace { get; set; } = new();
    public ControlFlowOptions ControlFlow { get; set; } = new();
    public SpacingOptions Spacing { get; set; } = new();
    public ModifiersOptions Modifiers { get; set; } = new();
    public OptimizationOptions Optimization { get; set; } = new();
    public JsInteropOptions JsInterop { get; set; } = new();
    public TernaryOptions Ternary { get; set; } = new();
    public RawStringsOptions RawStrings { get; set; } = new();
    public LogicalExpressionOptions LogicalExpressions { get; set; } = new();
    public RecordParameterOptions RecordParameters { get; set; } = new();
    public CallChainOptions CallChain { get; set; } = new();
}