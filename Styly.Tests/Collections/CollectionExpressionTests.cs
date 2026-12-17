using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Core;

namespace Styly.Tests.Collections;

public class CollectionExpressionTests
{
    [Fact]
    public void ConvertsOnlyExplicitlyTypedMatchingSingleDimensionalArrays()
    {
        const string source = "class C { int[] a = new int[] { 1, 2 }; int[] b = new int[0]; void M() { var x = new int[] { 1 }; object y = new int[] { 2 }; int[,] z = new int[,] { { 1 } }; } }";
        FormatOptions options = new();
        options.Collections = new() { PreferExpression = true };
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Equal(2, root.DescendantNodes().OfType<CollectionExpressionSyntax>().Count());
        Assert.Equal(3, root.DescendantNodes().OfType<ArrayCreationExpressionSyntax>().Count());
        Assert.Equal(result, CodeFormatter.Reformat(result, options));

    }

    [Fact]
    public void ConvertedArraysAreIdempotent()
    {
        FormatOptions options = new() { Collections = new() { PreferExpression = true } };
        string result = CodeFormatter.Reformat("class C { int[] a = new int[] { 1, 2 }; }", options);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public async Task DoesNotIntroduceCollectionExpressionsBeforeCSharp12()
    {
        using AdhocWorkspace workspace = new();
        var project = workspace.AddProject("test", LanguageNames.CSharp)
            .WithParseOptions(new CSharpParseOptions(LanguageVersion.CSharp11))
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        var document = project.AddDocument("test.cs", "class C { int[] x = new int[] { 1 }; }");
        FormatOptions options = new() { Collections = new() { PreferExpression = true } };
        var result = await CodeFormatter.ReformatAsync(document, options);
        var root = await result.GetSyntaxRootAsync();
        Assert.NotNull(root);
        Assert.Empty(root.DescendantNodes().OfType<CollectionExpressionSyntax>());
        Assert.Single(root.DescendantNodes().OfType<ArrayCreationExpressionSyntax>());
    }

    [Fact]
    public void PreservesCommentsAndCollectionConstructors()
    {
        const string source = "using System.Collections.Generic; class C { int[] a = new int[] { /*keep*/ 1 }; List<int> b = new List<int> { 1 }; List<int> c = new(); }";
        FormatOptions options = new();
        options.Collections = new() { PreferExpression = true };
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Empty(root.DescendantNodes().OfType<CollectionExpressionSyntax>());
        Assert.Contains("/*keep*/", result);
        Assert.Single(root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>());
        Assert.Single(root.DescendantNodes().OfType<ImplicitObjectCreationExpressionSyntax>());
    }
}
