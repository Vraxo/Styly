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
        result.Should().Contain("Next.Value");
        result.Should().Contain("/* keep */");
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void MoreExpressionStyles_OnlySimplifiesInterpolationOfStringLiteral()
    {
        const string source = "class C { string M(string x) => $\"{\"abc\".ToString()} {x.ToString()}\"; }";
        FormatOptions o = new(); o.Expressions.PreferSimplifiedInterpolation = true;
        string result = CodeFormatter.Reformat(source, o);
        var nodes = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<InterpolationSyntax>().ToArray();
        nodes[0].Expression.Should().BeOfType<LiteralExpressionSyntax>();
        nodes[1].Expression.Should().BeOfType<InvocationExpressionSyntax>();
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void MoreExpressionStyles_InfersOnlyExactlyMatchedDelegateParameters()
    {
        const string source = "using System; using System.Linq.Expressions; class C { Func<int,int> f = (int x) => x; Expression<Func<int,int>> e = (int x) => x; Func<int,int> g = (int /*keep*/ x) => x; }";
        FormatOptions o = new(); o.Expressions.PreferImplicitLambdaParameters = true;
        string result = CodeFormatter.Reformat(source, o);
        var nodes = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<ParenthesizedLambdaExpressionSyntax>().ToArray();
        nodes[0].ParameterList.Parameters[0].Type.Should().BeNull();
        nodes[1].ParameterList.Parameters[0].Type.Should().NotBeNull();
        nodes[2].ParameterList.Parameters[0].Type.Should().NotBeNull();
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void MoreExpressionStyles_NewOptionsDefaultOffAndParseFromToml()
    {
        ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Expressions.PreferImplicitLambdaParameters.Should().BeFalse();
        var options = ConfigurationToml.Deserialize("[format.expressions]\nprefer_implicit_lambda_parameters = true\nprefer_extended_property_pattern = true\nprefer_simplified_interpolation = true");
        options.Format.Expressions.PreferImplicitLambdaParameters.Should().BeTrue();
        options.Format.Expressions.PreferExtendedPropertyPattern.Should().BeTrue();
        options.Format.Expressions.PreferSimplifiedInterpolation.Should().BeTrue();
    }
}
