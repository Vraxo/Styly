using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class AdditionalStylesTests
{
    [Fact]
    public void AdditionalStyles_ChangesOnlyObjectTypeChecksAndPreservesComments()
    {
        const string source = "class C { bool M(object x) => x is object; bool N(object x) => x is /* keep */ object; bool P(object x) => x is string; }";
        FormatOptions o = new(); o.Expressions.PreferNullCheckOverObjectTypeCheck = true;
        string text = CodeFormatter.Reformat(source, o);
        Assert.Contains("x is not null", text);
        Assert.Contains("/* keep */", text);
        Assert.Contains("x is string", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void AdditionalStyles_LeavesExpressionTreeTypeChecksAndScopedPatternConditionsAlone()
    {
        const string source = "using System; using System.Linq.Expressions; class C { Expression<Func<object, bool>> e = x => x is object; bool M(object o) { return o is int i ? true : false; } }";
        FormatOptions o = new(); o.Expressions.PreferNullCheckOverObjectTypeCheck = true; o.Expressions.PreferIfOverBooleanConditionalReturn = true;
        string text = CodeFormatter.Reformat(source, o);
        Assert.Contains("x is object", text);
        Assert.Contains("o is int i ? true : false", text);
    }

    [Fact]
    public void AdditionalStyles_ConvertsBooleanLiteralConditionalReturns()
    {
        const string source = "class C { bool M(bool b) { return b ? true : false; } bool N(bool b) { return b ? /* keep */ true : false; } }";
        FormatOptions o = new(); o.Expressions.PreferIfOverBooleanConditionalReturn = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        Assert.Single(root.DescendantNodes().OfType<IfStatementSyntax>());
        Assert.Single(root.DescendantNodes().OfType<ConditionalExpressionSyntax>());
        Assert.Contains("/* keep */", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void AdditionalStyles_AddsStaticOnlyToLiteralBodiesWithKnownDelegateTarget()
    {
        const string source = "using System; using System.Linq.Expressions; class C { Func<int> f = () => 1; Expression<Func<int>> e = () => 1; void M() { int L() => 1; int N(int x) => x; } }";
        FormatOptions o = new(); o.Expressions.PreferStaticLiteralLambdas = true; o.Expressions.PreferStaticLiteralLocalFunctions = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        var lambdas = root.DescendantNodes().OfType<ParenthesizedLambdaExpressionSyntax>().ToArray();
        Assert.Contains(lambdas[0].Modifiers, x => x.IsKind(SyntaxKind.StaticKeyword));
        Assert.Empty(lambdas[1].Modifiers);
        var locals = root.DescendantNodes().OfType<LocalFunctionStatementSyntax>().ToArray();
        Assert.Contains(locals[0].Modifiers, x => x.IsKind(SyntaxKind.StaticKeyword));
        Assert.Empty(locals[1].Modifiers);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void AdditionalStyles_CoalescesOnlyUncapturedStringParameters()
    {
        const string source = "class C { string M(string x) => x is null ? \"fallback\" : x; string N(string x) { System.Func<string> f = () => x; return x is null ? \"fallback\" : x; } }";
        FormatOptions o = new(); o.Expressions.PreferCoalesceForNullParameter = true;
        string text = CodeFormatter.Reformat(source, o);
        // The conservative implementation requires a block body for capture checks.
        Assert.Equal(2, CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<ConditionalExpressionSyntax>().Count());
        const string supported = "class C { string M(string x) { return x is null ? \"fallback\" : x; } }";
        text = CodeFormatter.Reformat(supported, o);
        Assert.Contains("x ?? \"fallback\"", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void AdditionalStyles_ConvertsOnlyGenericTypesWithinNameof()
    {
        const string source = "using System.Collections.Generic; class C { string M() => nameof(List<int>); string N() => nameof(List</* keep */ int>); }";
        FormatOptions o = new(); o.Expressions.PreferUnboundGenericInNameof = true;
        string text = CodeFormatter.Reformat(source, o);
        Assert.Contains("nameof(List<>)", text);
        Assert.Contains("/* keep */", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void AdditionalStyles_NewRulesDefaultOffAndParseFromToml()
    {
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_null_check_over_object_type_check = true\nprefer_if_over_boolean_conditional_return = true\nprefer_static_literal_local_functions = true\nprefer_static_literal_lambdas = true\nprefer_coalesce_for_null_parameter = true\nprefer_unbound_generic_in_nameof = true");
        Assert.True(config.Format.Expressions.PreferUnboundGenericInNameof);
        Assert.True(config.Format.Expressions.PreferStaticLiteralLambdas);
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Expressions.PreferStaticLiteralLambdas);
    }
}
