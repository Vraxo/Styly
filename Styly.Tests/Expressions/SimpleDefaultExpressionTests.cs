using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class SimpleDefaultExpressionTests
{
    [Fact]
    public void SimpleDefaultExpression_SimplifiesExplicitlyTypedVariablesWhenEnabled()
    {
        const string source = "class C { int x = default(int); void M() { string y = default(string); } }";
        FormatOptions options = new();
        options.Expressions.PreferSimpleDefaultExpression = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Empty(root.DescendantNodes().OfType<DefaultExpressionSyntax>());
        Assert.Equal(2, root.DescendantNodes().OfType<LiteralExpressionSyntax>().Count(n => n.IsKind(SyntaxKind.DefaultLiteralExpression)));
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void SimpleDefaultExpression_SkipsInferenceConversionsCommentsAndArguments()
    {
        const string source = "class C { void M() { var x = default(int); int? y = default(int); int z = default(/*keep*/ int); N(default(int)); } void N(int x) {} }";
        FormatOptions options = new();
        options.Expressions.PreferSimpleDefaultExpression = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Equal(4, root.DescendantNodes().OfType<DefaultExpressionSyntax>().Count());
        Assert.Contains("/*keep*/", result);
    }

    [Fact]
    public void SimpleDefaultExpression_IsDisabledByDefaultAndConfigurableInToml()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.False(defaults.Format.Expressions.PreferSimpleDefaultExpression);
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_simple_default_expression = true");
        Assert.True(config.Format.Expressions.PreferSimpleDefaultExpression);
        var root = CSharpSyntaxTree.ParseText(CodeFormatter.Reformat("class C { int x = default(int); }", new())).GetRoot();
        Assert.Single(root.DescendantNodes().OfType<DefaultExpressionSyntax>());
    }
}
