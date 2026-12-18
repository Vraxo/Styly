using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class PreferNotPatternTests
{
    [Fact]
    public void PreferNotPattern_ConvertsNegatedNullPatternAndIsIdempotent()
    {
        const string source = "class C { bool M(object x) => !(x is null); }";
        FormatOptions options = new();
        options.Expressions.PreferNotPattern = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Single(root.DescendantNodes().OfType<UnaryPatternSyntax>());
        Assert.Contains("is not null", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void PreferNotPattern_SkipsVariablePatternsAndComments()
    {
        const string source = "class C { bool M(object x) => !(x is string s) || !(x is /*keep*/ null); }";
        FormatOptions options = new();
        options.Expressions.PreferNotPattern = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Empty(root.DescendantNodes().OfType<UnaryPatternSyntax>());
        Assert.Contains("/*keep*/", result);
    }

    [Fact]
    public void PreferNotPattern_LeavesCompoundPatternsUnchangedToPreservePrecedence()
    {
        const string source = "class C { bool M(int x) => !(x is < 0 or > 10); }";
        FormatOptions options = new();
        options.Expressions.PreferNotPattern = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Empty(root.DescendantNodes().OfType<UnaryPatternSyntax>());
        Assert.Single(root.DescendantNodes().OfType<BinaryPatternSyntax>());
    }

    [Fact]
    public void PreferNotPattern_NotPatternRuleIsOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.False(defaults.Format.Expressions.PreferNotPattern);
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_not_pattern = true");
        Assert.True(config.Format.Expressions.PreferNotPattern);
    }
}
