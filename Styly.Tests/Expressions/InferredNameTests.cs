using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class InferredNameTests
{
    [Fact]
    public void InferredName_RemovesMatchingTupleNamesOnlyWhenEnabled()
    {
        const string source = "class C { object M(int count, int value) => (count: count, different: value); }";
        FormatOptions options = new();
        options.Expressions.PreferInferredTupleNames = true;
        string result = CodeFormatter.Reformat(source, options);
        var tuple = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<TupleExpressionSyntax>().Single();
        tuple.Arguments[0].NameColon.Should().BeNull();
        tuple.Arguments[1].NameColon.Should().NotBeNull();
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void InferredName_LeavesReservedDuplicateAndCommentedTupleNamesAlone()
    {
        const string source = "class C { object M(int Item1, int x) => (Item1: Item1, x: /*keep*/ x); }";
        FormatOptions options = new();
        options.Expressions.PreferInferredTupleNames = true;
        string result = CodeFormatter.Reformat(source, options);
        var tuple = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<TupleExpressionSyntax>().Single();
        tuple.Arguments.Should().AllSatisfy(a => a.NameColon.Should().NotBeNull());
        result.Should().Contain("/*keep*/");
    }

    [Fact]
    public void InferredName_KeepsExplicitNamesWhenOtherTupleElementsMayInferCollidingNames()
    {
        const string source = "class C { static int x; object M(int x) => (x: x, C.x); }";
        FormatOptions options = new();
        options.Expressions.PreferInferredTupleNames = true;
        string result = CodeFormatter.Reformat(source, options);
        var tuple = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<TupleExpressionSyntax>().Single();
        tuple.Arguments[0].NameColon.Should().NotBeNull();
    }

    [Fact]
    public void InferredName_RemovesMatchingAnonymousNamesButPreservesDifferentNamesAndComments()
    {
        const string source = "class C { object M(int x, int y) => new { x = x, other = y, y = /*keep*/ y }; }";
        FormatOptions options = new();
        options.Expressions.PreferInferredAnonymousTypeMemberNames = true;
        string result = CodeFormatter.Reformat(source, options);
        var anonymous = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<AnonymousObjectCreationExpressionSyntax>().Single();
        anonymous.Initializers[0].NameEquals.Should().BeNull();
        anonymous.Initializers[1].NameEquals.Should().NotBeNull();
        anonymous.Initializers[2].NameEquals.Should().NotBeNull();
        result.Should().Contain("/*keep*/");
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void InferredName_OptionsAreOptInAndUseToml()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.Expressions.PreferInferredTupleNames.Should().BeFalse();
        defaults.Format.Expressions.PreferInferredAnonymousTypeMemberNames.Should().BeFalse();
        var configured = ConfigurationToml.Deserialize("[format.expressions]\nprefer_inferred_tuple_names = true\nprefer_inferred_anonymous_type_member_names = true");
        configured.Format.Expressions.PreferInferredTupleNames.Should().BeTrue();
        configured.Format.Expressions.PreferInferredAnonymousTypeMemberNames.Should().BeTrue();
    }
}
