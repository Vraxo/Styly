using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class MoreExpressionStylesTests
{
    [Fact]
    public void MoreExpressionStyles_FlattensSingleNestedPropertyPatternButKeepsComments()
    {
        const string source = "class C { bool M(C c) => c is { Next: { Value: 1 } }; bool N(C c) => c is { Next: { Value: /* keep */ 1 } }; C Next => this; int Value => 1; }";
        FormatOptions o = new(); o.Expressions.PreferExtendedPropertyPattern = true;
        string result = CodeFormatter.Reformat(source, o);
        Assert.Contains("Next.Value", result);
        Assert.Contains("/* keep */", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void MoreExpressionStyles_OnlySimplifiesInterpolationOfStringLiteral()
    {
        const string source = "class C { string M(string x) => $\"{\"abc\".ToString()} {x.ToString()}\"; }";
        FormatOptions o = new(); o.Expressions.PreferSimplifiedInterpolation = true;
        string result = CodeFormatter.Reformat(source, o);
        var nodes = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<InterpolationSyntax>().ToArray();
        Assert.IsType<LiteralExpressionSyntax>(nodes[0].Expression);
        Assert.IsType<InvocationExpressionSyntax>(nodes[1].Expression);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void MoreExpressionStyles_InfersOnlyExactlyMatchedDelegateParameters()
    {
        const string source = "using System; using System.Linq.Expressions; class C { Func<int,int> f = (int x) => x; Expression<Func<int,int>> e = (int x) => x; Func<int,int> g = (int /*keep*/ x) => x; }";
        FormatOptions o = new(); o.Expressions.PreferImplicitLambdaParameters = true;
        string result = CodeFormatter.Reformat(source, o);
        var nodes = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<ParenthesizedLambdaExpressionSyntax>().ToArray();
        Assert.Null(nodes[0].ParameterList.Parameters[0].Type);
        Assert.NotNull(nodes[1].ParameterList.Parameters[0].Type);
        Assert.NotNull(nodes[2].ParameterList.Parameters[0].Type);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void MoreExpressionStyles_NewOptionsDefaultOffAndParseFromToml()
    {
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Expressions.PreferImplicitLambdaParameters);
        var options = ConfigurationToml.Deserialize("[format.expressions]\nprefer_implicit_lambda_parameters = true\nprefer_extended_property_pattern = true\nprefer_simplified_interpolation = true");
        Assert.True(options.Format.Expressions.PreferImplicitLambdaParameters);
        Assert.True(options.Format.Expressions.PreferExtendedPropertyPattern);
        Assert.True(options.Format.Expressions.PreferSimplifiedInterpolation);
    }
}
