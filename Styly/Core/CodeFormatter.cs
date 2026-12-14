using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.CallChain;
using Styly.Collections;
using Styly.Initializer;
using Styly.JsInterop;
using Styly.LogicalExpression;
using Styly.Modifier;
using Styly.Namespace;
using Styly.Optimization;
using Styly.RawStrings;
using Styly.RecordParameters;
using Styly.Spacing;
using Styly.Ternary;
using Styly.Usings;
using Styly.Variables;

namespace Styly.Core;

public static class CodeFormatter
{
    public static async Task<Document> ReformatAsync(Document document, FormatOptions formatOptions)
    {
        SyntaxNode root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException("Could not get syntax root.");

        IEnumerable<Diagnostic> diagnostics = root.GetDiagnostics();

        if (diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            Diagnostic firstError = diagnostics.First(d => d.Severity == DiagnosticSeverity.Error);
            throw new InvalidOperationException($"Syntax error at {firstError.Location.GetLineSpan().StartLinePosition}: {firstError.GetMessage()}");
        }

        root = ApplyBasicCleaning(root);
        document = document.WithSyntaxRoot(root);
        document = await ApplySemanticRewritersAsync(document, formatOptions);
        root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException();
        root = ApplySyntacticRewriters(root, formatOptions);

        return document.WithSyntaxRoot(root);
    }

    public static async Task<string> ReformatScriptAsync(string sourceText, FormatOptions formatOptions)
    {
        using AdhocWorkspace workspace = new();

        IEnumerable<PortableExecutableReference> references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "")
            .Split(Path.PathSeparator)
            .Where(path => !string.IsNullOrEmpty(path) && File.Exists(path))
            .Select(path => MetadataReference.CreateFromFile(path));

        Project project = workspace.AddProject("ScriptProject", LanguageNames.CSharp).WithMetadataReferences(references);

        Document document = project.AddDocument("Script.cs", sourceText);
        return await ReformatDocumentInternalAsync(document, formatOptions);
    }

    private static async Task<string> ReformatDocumentInternalAsync(Document document, FormatOptions formatOptions)
    {
        Document formatted = await ReformatAsync(document, formatOptions);
        return (await formatted.GetTextAsync()).ToString();
    }

    public static string Reformat(string sourceText, FormatOptions formatOptions)
    {
        return ReformatScriptAsync(sourceText, formatOptions).GetAwaiter().GetResult();
    }

    private static SyntaxNode ApplyBasicCleaning(SyntaxNode root)
    {
        root = new LayoutAnnotator().Visit(root);

        return root.NormalizeWhitespace(indentation: "    ", eol: """


        """);
    }

    private static async Task<Document> ApplySemanticRewritersAsync(Document document, FormatOptions options)
    {
        if (options.Variables?.UseVar is not null)
        {
            (SemanticModel? model, SyntaxNode? root) = await GetContext(document);
            SyntaxNode newRoot = GetNewRoot(options, model, root);

            document = document.WithSyntaxRoot(newRoot);
        }

        if (options.Collections?.PreferExpression == true)
        {
            (SemanticModel? model, SyntaxNode? root) = await GetContext(document);
            document = document.WithSyntaxRoot(new CollectionExpressionRewriter(model).Visit(root));
        }

        if (options.Modifiers.MakeStaticWhenPossible)
        {
            (SemanticModel? model, SyntaxNode? root) = await GetContext(document);
            document = document.WithSyntaxRoot(new StaticModifierRewriter(model).Visit(root));
        }

        if (options.Optimization.PreferLengthCountOverAny)
        {
            (SemanticModel? model, SyntaxNode? root) = await GetContext(document);
            document = document.WithSyntaxRoot(new EnumerableAnyRewriter(model).Visit(root));
        }

        if (options.Optimization.PreferNullPatterns)
        {
            (SemanticModel _, SyntaxNode? root) = await GetContext(document);
            document = document.WithSyntaxRoot(new NullCheckPatternRewriter().Visit(root));
        }

        if (options.JsInterop.GuardUnguardedCalls)
        {
            (SemanticModel model, SyntaxNode? root) = await GetContext(document);
            document = document.WithSyntaxRoot(new JsInteropGuardRewriter(model).Visit(root));
        }

        if (options.Usings.RemoveUnused)
        {
            return await NameMe(document);
        }

        return document;
    }

    private static SyntaxNode GetNewRoot(FormatOptions options, SemanticModel model, SyntaxNode root)
    {
        return options.Variables.UseVar == UseVarOption.Never
            ? new VarToExplicitTypeRewriter(model).Visit(root)
            : new ExplicitTypeToVarRewriter(model, options.Variables.UseVar.Value).Visit(root);
    }

    private static async Task<Document> NameMe(Document document)
    {
        (SemanticModel? model, SyntaxNode? root) = await GetContext(document);

        IEnumerable<UsingDirectiveSyntax> unused = model
            .GetDiagnostics()
            .Where(d => d.Id == "CS8019")
            .Select(d => root.FindNode(d.Location.SourceSpan))
            .OfType<UsingDirectiveSyntax>();

        if (!unused.Any())
        {
            return document;
        }

        return document.WithSyntaxRoot(root.RemoveNodes(unused, SyntaxRemoveOptions.KeepNoTrivia)!);
    }

    private static async Task<(SemanticModel, SyntaxNode)> GetContext(Document document)
    {
        SemanticModel semanticModel = await document.GetSemanticModelAsync()
            ?? throw new Exception();

        SyntaxNode syntaxNode = await document.GetSyntaxRootAsync()
            ?? throw new Exception();

        return (semanticModel, syntaxNode);
    }

    private static SyntaxNode? ApplySyntacticRewriters(SyntaxNode root, FormatOptions options)
    {
        root = new NamespaceRewriter(options.Namespace).Visit(root);
        root = new RecordParameterRewriter(options.RecordParameters).Visit(root);
        root = new InitializerRewriter(options.Initializers).Visit(root);
        root = new TernaryRewriter(options.Ternary).Visit(root);
        root = new RawStringRewriter(options.RawStrings).Visit(root);
        root = new LogicalExpressionRewriter(options.LogicalExpressions).Visit(root);
        root = new CallChainRewriter(options.CallChain).Visit(root);

        root = new StructuralSpacingRewriter().Visit(root);
        root = new VerticalRhythmRewriter(options.Spacing).Visit(root);

        if (options.Usings.Sort == UsingSortOrder.Alphabetical)
        {
            root = new UsingSorterRewriter().Visit(root);
        }

        root = new TrailingTriviaTrimmer().Visit(root);
        return new TokenSpacingCleanupRewriter().Visit(root);
    }
}