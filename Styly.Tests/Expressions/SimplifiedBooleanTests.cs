using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class SimplifiedBooleanTests
{
    [Fact]
    public void SimplifiedBoolean_SimplifiesBoolComparisonsWithoutLosingPrecedence()
    {
        const string source = "class C { bool M(bool x, bool y) => (x == true) && (false != y); }";
        FormatOptions options = new();
        options.Expressions.PreferSimplifiedBooleanExpressions = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<BinaryExpressionSyntax>().Should().NotContain(n =>
            n.IsKind(SyntaxKind.EqualsExpression) || n.IsKind(SyntaxKind.NotEqualsExpression));
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void SimplifiedBoolean_LeavesNullableBoolAndCommentedCasesAlone()
    {
        const string source = "class C { bool M(bool? x, bool y) => (x == true) && (y == /*keep*/ true); }";
        FormatOptions options = new();
        options.Expressions.PreferSimplifiedBooleanExpressions = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<BinaryExpressionSyntax>().Count(n => n.IsKind(SyntaxKind.EqualsExpression)).Should().Be(2);
        result.Should().Contain("/*keep*/");
    }

    [Fact]
    public void SimplifiedBoolean_BooleanRuleIsOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.Expressions.PreferSimplifiedBooleanExpressions.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_simplified_boolean_expressions = true");
        config.Format.Expressions.PreferSimplifiedBooleanExpressions.Should().BeTrue();
    }
}
