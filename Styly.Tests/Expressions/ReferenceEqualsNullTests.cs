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
        root.DescendantNodes().OfType<InvocationExpressionSyntax>().Should().BeEmpty();
        root.DescendantNodes().OfType<IsPatternExpressionSyntax>().Count().Should().Be(2);
        result.Should().Contain("!(x is null)");
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void ReferenceEqualsNull_SkipsOtherMethodsAndComments()
    {
        const string source = "class C { static bool ReferenceEquals(object x, object y) => false; bool M(object x) => ReferenceEquals(x, null) || object.ReferenceEquals(x, /*keep*/ null); }";
        FormatOptions options = new();
        options.Expressions.PreferNullPatternOverReferenceEquals = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<InvocationExpressionSyntax>().Count().Should().Be(2);
        result.Should().Contain("/*keep*/");
    }

    [Fact]
    public void ReferenceEqualsNull_IsOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.Expressions.PreferNullPatternOverReferenceEquals.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_null_pattern_over_reference_equals = true");
        config.Format.Expressions.PreferNullPatternOverReferenceEquals.Should().BeTrue();
        string result = CodeFormatter.Reformat("class C { bool M(object x) => object.ReferenceEquals(x, null); }", new());
        result.Should().Contain("ReferenceEquals");
    }
}
