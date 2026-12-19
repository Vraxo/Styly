using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class TargetTypedNewTests
{
    [Fact]
    public void TargetTypedNew_ConvertsOnlyWhenAnExplicitVariableTypeExactlyMatches()
    {
        const string source = "class C { C field = new C(); void M() { C value = new C(); var inferred = new C(); object different = new C(); } }";
        FormatOptions options = new();
        options.Expressions.PreferTargetTypedNew = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<ImplicitObjectCreationExpressionSyntax>().Count().Should().Be(2);
        root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Count().Should().Be(2);
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void TargetTypedNew_SkipsCommentsAndUnresolvedTypes()
    {
        const string source = "class C { C field = new /*keep*/ C(); Unknown x = new Unknown(); }";
        FormatOptions options = new();
        options.Expressions.PreferTargetTypedNew = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Count().Should().Be(2);
        root.DescendantNodes().OfType<ImplicitObjectCreationExpressionSyntax>().Should().BeEmpty();
        result.Should().Contain("/*keep*/");
    }

    [Fact]
    public void TargetTypedNew_RuleIsOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.Expressions.PreferTargetTypedNew.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_target_typed_new = true");
        config.Format.Expressions.PreferTargetTypedNew.Should().BeTrue();
    }
}
