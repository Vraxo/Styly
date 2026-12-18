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
        Assert.Null(tuple.Arguments[0].NameColon);
        Assert.NotNull(tuple.Arguments[1].NameColon);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void InferredName_LeavesReservedDuplicateAndCommentedTupleNamesAlone()
    {
        const string source = "class C { object M(int Item1, int x) => (Item1: Item1, x: /*keep*/ x); }";
        FormatOptions options = new();
        options.Expressions.PreferInferredTupleNames = true;
        string result = CodeFormatter.Reformat(source, options);
        var tuple = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<TupleExpressionSyntax>().Single();
        Assert.All(tuple.Arguments, a => Assert.NotNull(a.NameColon));
        Assert.Contains("/*keep*/", result);
    }

    [Fact]
    public void InferredName_KeepsExplicitNamesWhenOtherTupleElementsMayInferCollidingNames()
    {
        const string source = "class C { static int x; object M(int x) => (x: x, C.x); }";
        FormatOptions options = new();
        options.Expressions.PreferInferredTupleNames = true;
        string result = CodeFormatter.Reformat(source, options);
        var tuple = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<TupleExpressionSyntax>().Single();
        Assert.NotNull(tuple.Arguments[0].NameColon);
    }

    [Fact]
    public void InferredName_RemovesMatchingAnonymousNamesButPreservesDifferentNamesAndComments()
    {
        const string source = "class C { object M(int x, int y) => new { x = x, other = y, y = /*keep*/ y }; }";
        FormatOptions options = new();
        options.Expressions.PreferInferredAnonymousTypeMemberNames = true;
        string result = CodeFormatter.Reformat(source, options);
        var anonymous = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<AnonymousObjectCreationExpressionSyntax>().Single();
        Assert.Null(anonymous.Initializers[0].NameEquals);
        Assert.NotNull(anonymous.Initializers[1].NameEquals);
        Assert.NotNull(anonymous.Initializers[2].NameEquals);
        Assert.Contains("/*keep*/", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void InferredName_OptionsAreOptInAndUseToml()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.False(defaults.Format.Expressions.PreferInferredTupleNames);
        Assert.False(defaults.Format.Expressions.PreferInferredAnonymousTypeMemberNames);
        var configured = ConfigurationToml.Deserialize("[format.expressions]\nprefer_inferred_tuple_names = true\nprefer_inferred_anonymous_type_member_names = true");
        Assert.True(configured.Format.Expressions.PreferInferredTupleNames);
        Assert.True(configured.Format.Expressions.PreferInferredAnonymousTypeMemberNames);
    }
}
