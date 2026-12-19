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
        root.DescendantNodes().OfType<UnaryPatternSyntax>().Should().ContainSingle();
        result.Should().Contain("is not null");
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void PreferNotPattern_SkipsVariablePatternsAndComments()
    {
        const string source = "class C { bool M(object x) => !(x is string s) || !(x is /*keep*/ null); }";
        FormatOptions options = new();
        options.Expressions.PreferNotPattern = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<UnaryPatternSyntax>().Should().BeEmpty();
        result.Should().Contain("/*keep*/");
    }

    [Fact]
    public void PreferNotPattern_LeavesCompoundPatternsUnchangedToPreservePrecedence()
    {
        const string source = "class C { bool M(int x) => !(x is < 0 or > 10); }";
        FormatOptions options = new();
        options.Expressions.PreferNotPattern = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<UnaryPatternSyntax>().Should().BeEmpty();
        root.DescendantNodes().OfType<BinaryPatternSyntax>().Should().ContainSingle();
    }

    [Fact]
    public void PreferNotPattern_NotPatternRuleIsOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.Expressions.PreferNotPattern.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_not_pattern = true");
        config.Format.Expressions.PreferNotPattern.Should().BeTrue();
    }
}
