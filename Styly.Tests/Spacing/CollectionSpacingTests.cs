using Microsoft.CodeAnalysis.CSharp;
using Styly.Cli;
using Styly.Spacing;
using Styly.Core;

namespace Styly.Tests.Spacing;

public class CollectionSpacingTests
{
    [Fact]
    public async Task CompactSpacingHandlesSpreadsAndIsIdempotent()
    {
        const string source = "class C { int[] M(int[] xs) { int[] a = [ ..xs ]; int[] b = [ 1, 2 ]; return [ ..a, ..b ]; } }";
        var options = new FormatOptions();
        options.Whitespace.CompactCollectionExpressionSpacing = true;
        string result = await CodeFormatter.ReformatScriptAsync(source, options);
        Assert.Contains("[.. xs]", result);
        Assert.Contains("[1, 2]", result);
        Assert.Contains("[.. a, .. b]", result);
        Assert.Equal(result, await CodeFormatter.ReformatScriptAsync(result, options));
        var legacy = await CodeFormatter.ReformatScriptAsync(source, new FormatOptions());
        Assert.Contains("[ ..xs ]", legacy);
        Assert.True(ConfigurationToml.Deserialize("[format.whitespace]\ncompact_collection_expression_spacing = true").Format.Whitespace.CompactCollectionExpressionSpacing);
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Whitespace.CompactCollectionExpressionSpacing);
    }

    [Fact]
    public async Task CommentsAndMultilineGapsAreNotRemoved()
    {
        const string source = "class C { int[] M(int[] xs) => [ /* comment */ ..xs ]; }";
        var options = new FormatOptions();
        options.Whitespace.CompactCollectionExpressionSpacing = true;
        string result = await CodeFormatter.ReformatScriptAsync(source, options);
        Assert.Contains("/* comment */", result);
        Assert.Equal(result, await CodeFormatter.ReformatScriptAsync(result, options));
    }
    [Fact]
    public void CompactRewriterDoesNotRemoveMultilineOrCommentGaps()
    {
        const string source = "class C { int[] M(int[] xs) => [\n /* before */ ..\n xs /* after */\n]; }";
        var root = CSharpSyntaxTree.ParseText(source).GetRoot();
        string result = new CollectionSpacingRewriter().Visit(root)!.ToFullString();
        Assert.Equal(source, result);
    }
}
