using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Core;
using Styly.Tests.Core;
using Styly.Namespace;

namespace Styly.Tests.Namespace;

public class NamespaceTests : FormatterTestBase
{
    [Fact]
    public static void Namespace_BlockToFile_ConvertsAndRemovesIndentation()
    {
        string input = """
            namespace MySpace
            {
                public class MyClass
                {
                    public void M() { }
                }
            }
            """;

        string expected = """
            namespace MySpace;

            public class MyClass
            {
                public void M()
                {
                }
            }
            """;

        FormatOptions options = new()
        {
            Namespace = NamespaceFormat.File
        };

        AssertFormatting(input, expected, options);
    }
    [Theory]
    [InlineData("namespace A { class C {} } class Outside {}")]
    [InlineData("namespace A { class C {} } namespace B { class D {} }")]
    [InlineData("namespace A { /* keep */ class C {} }")]
    [InlineData("namespace /* keep */ A { class C {} }")]
    public static void FileScopedConversionSkipsUnsafeContexts(string input)
    {
        string output = CodeFormatter.Reformat(input, new FormatOptions());
        var root = CSharpSyntaxTree.ParseText(output).GetRoot();
        Assert.Empty(root.DescendantNodes().OfType<FileScopedNamespaceDeclarationSyntax>());
        if (input.Contains("/* keep */")) Assert.Contains("/* keep */", output);
    }

    [Fact]
    public static async Task FileScopedConversionRequiresCSharp10()
    {
        using AdhocWorkspace workspace = new();
        var project = workspace.AddProject("test", LanguageNames.CSharp)
            .WithParseOptions(new CSharpParseOptions(LanguageVersion.CSharp9))
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        var document = project.AddDocument("C.cs", "namespace A { class C {} }");
        var formatted = await CodeFormatter.ReformatAsync(document, new FormatOptions());
        var root = await formatted.GetSyntaxRootAsync();
        Assert.NotNull(root);
        Assert.Single(root.DescendantNodes().OfType<NamespaceDeclarationSyntax>());
        Assert.Empty(root.DescendantNodes().OfType<FileScopedNamespaceDeclarationSyntax>());
    }
}