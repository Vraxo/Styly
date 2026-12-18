using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class ReferenceEqualsNullTests
{
    [Fact]
    public void ReferenceEqualsNull_RewritesVerifiedFrameworkCallsAndPreservesNegationPrecedence()
    {
        const string source = "class C { bool M(object x) => !object.ReferenceEquals(x, null) && object.ReferenceEquals(null, x); }";
        FormatOptions options = new();
        options.Expressions.PreferNullPatternOverReferenceEquals = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Empty(root.DescendantNodes().OfType<InvocationExpressionSyntax>());
        Assert.Equal(2, root.DescendantNodes().OfType<IsPatternExpressionSyntax>().Count());
        Assert.Contains("!(x is null)", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void ReferenceEqualsNull_SkipsOtherMethodsAndComments()
    {
        const string source = "class C { static bool ReferenceEquals(object x, object y) => false; bool M(object x) => ReferenceEquals(x, null) || object.ReferenceEquals(x, /*keep*/ null); }";
        FormatOptions options = new();
        options.Expressions.PreferNullPatternOverReferenceEquals = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Equal(2, root.DescendantNodes().OfType<InvocationExpressionSyntax>().Count());
        Assert.Contains("/*keep*/", result);
    }

    [Fact]
    public void ReferenceEqualsNull_IsOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.False(defaults.Format.Expressions.PreferNullPatternOverReferenceEquals);
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_null_pattern_over_reference_equals = true");
        Assert.True(config.Format.Expressions.PreferNullPatternOverReferenceEquals);
        string result = CodeFormatter.Reformat("class C { bool M(object x) => object.ReferenceEquals(x, null); }", new());
        Assert.Contains("ReferenceEquals", result);
    }
}
