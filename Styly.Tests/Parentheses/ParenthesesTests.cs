using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Parentheses;

public class ParenthesesTests
{
    [Fact]
    public void AddsSelectedClarityParenthesesAndRemovesSimpleOperands()
    {
        const string source = "class C { bool M(int a, int b, int c) => (a) + b * c > 0 && a < b || b < c; }";
        FormatOptions o = new();
        o.Parentheses.AddArithmeticClarity = true;
        o.Parentheses.AddRelationalClarity = true;
        o.Parentheses.AddOtherBinaryClarity = true;
        o.Parentheses.RemoveSimpleOperandParentheses = true;
        string result = CodeFormatter.Reformat(source, o);
        Assert.Contains("b * c)", result);
        Assert.DoesNotContain("(a)", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void LeavesCommentsAndAlreadyParenthesizedExpressionsAlone()
    {
        const string source = "class C { int M(int a, int b, int c) => (a /* keep */) + (b * c); }";
        FormatOptions o = new();
        o.Parentheses.AddArithmeticClarity = true;
        o.Parentheses.RemoveSimpleOperandParentheses = true;
        string result = CodeFormatter.Reformat(source, o);
        Assert.Contains("/* keep */", result);
        Assert.Equal(2, CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<ParenthesizedExpressionSyntax>().Count());
    }

    [Fact]
    public void ClarityAvoidsUnnecessarySamePrecedenceAndComparisonParentheses()
    {
        const string source = "class C { bool M(int a, int b, int c, bool x, bool y, bool z) => a < b && b < c || x && y && z; }";
        FormatOptions options = new();
        options.Parentheses.AddArithmeticClarity = true;
        options.Parentheses.AddRelationalClarity = true;
        options.Parentheses.AddOtherBinaryClarity = true;
        string result = CodeFormatter.Reformat(source, options);
        Assert.Contains("(a < b && b < c) || (x && y && z)", result);
        Assert.DoesNotContain("(a < b)", result);
        Assert.DoesNotContain("(x && y)", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void OptionsDefaultOffAndDeserialize()
    {
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Parentheses.AddArithmeticClarity);
        Assert.True(ConfigurationToml.Deserialize("[format.parentheses]\nadd_arithmetic_clarity = true").Format.Parentheses.AddArithmeticClarity);
    }
}
