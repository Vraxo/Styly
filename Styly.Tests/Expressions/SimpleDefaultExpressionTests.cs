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
        root.DescendantNodes().OfType<DefaultExpressionSyntax>().Should().BeEmpty();
        root.DescendantNodes().OfType<LiteralExpressionSyntax>().Count(n => n.IsKind(SyntaxKind.DefaultLiteralExpression)).Should().Be(2);
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void SimpleDefaultExpression_SkipsInferenceConversionsCommentsAndArguments()
    {
        const string source = "class C { void M() { var x = default(int); int? y = default(int); int z = default(/*keep*/ int); N(default(int)); } void N(int x) {} }";
        FormatOptions options = new();
        options.Expressions.PreferSimpleDefaultExpression = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<DefaultExpressionSyntax>().Count().Should().Be(4);
        result.Should().Contain("/*keep*/");
    }

    [Fact]
    public void SimpleDefaultExpression_IsDisabledByDefaultAndConfigurableInToml()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.Expressions.PreferSimpleDefaultExpression.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_simple_default_expression = true");
        config.Format.Expressions.PreferSimpleDefaultExpression.Should().BeTrue();
        var root = CSharpSyntaxTree.ParseText(CodeFormatter.Reformat("class C { int x = default(int); }", new())).GetRoot();
        root.DescendantNodes().OfType<DefaultExpressionSyntax>().Should().ContainSingle();
    }
}
