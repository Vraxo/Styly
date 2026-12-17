using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.CallChain;
using Styly.Collections;
using Styly.ControlFlow;
using Styly.Expressions;
using Styly.ExpressionBodies;
using Styly.Parentheses;
using Styly.UsingDeclarations;
using Styly.Initializer;
using Styly.JsInterop;
using Styly.LogicalExpression;
using Styly.Modifier;
using Styly.Namespace;
using Styly.Optimization;
using Styly.RawStrings;
using Styly.Qualification;
using Styly.PredefinedTypes;
using Styly.RecordParameters;
using Styly.Spacing;
using Styly.Ternary;
using Styly.Usings;
using Styly.Variables;
using Styly.Whitespace;

namespace Styly.Core;

public static class CodeFormatter
{
    public static async Task<Document> ReformatAsync(Document document, FormatOptions formatOptions)
    {
        IndentationRewriter.Validate(formatOptions.Whitespace);
        SyntaxNode root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException("Could not get syntax root.");

        IEnumerable<Diagnostic> diagnostics = root.GetDiagnostics();

        if (diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            Diagnostic firstError = diagnostics.First(d => d.Severity == DiagnosticSeverity.Error);
            throw new InvalidOperationException($"Syntax error at {firstError.Location.GetLineSpan().StartLinePosition}: {firstError.GetMessage()}");
        }

        if (formatOptions.Whitespace.HasPreservation())
            root = TriviaPreservation.Capture(root, formatOptions.Whitespace);

        if (formatOptions.Expressions.PreferInferredTupleNames || formatOptions.Expressions.PreferInferredAnonymousTypeMemberNames)
        {
            root = new InferredNameRewriter(formatOptions.Expressions).Visit(root)!;
        }
        if (formatOptions.ControlFlow.Braces == BraceStyle.Always)
        {
            root = new ControlFlowBraceRewriter().Visit(root)!;
        }
        if (formatOptions.Usings.MoveGlobalQualifiedOutsideNamespace)
            root = new GlobalUsingPlacementRewriter().Visit(root)!;
        root = new AdditionalSyntacticStylesRewriter(formatOptions.Expressions).Visit(root)!;
        if (formatOptions.Expressions.PreferThrowExpressionForLiteralReturn)
            root = new ThrowExpressionRewriter().Visit(root)!;
        root = new ConservativeModifierRewriter(formatOptions.Modifiers).Visit(root)!;
        if (formatOptions.Expressions.PreferExtendedPropertyPattern)
            root = new ExtendedPropertyPatternRewriter().Visit(root)!;
        if (formatOptions.Expressions.PreferSimplifiedInterpolation)
            root = new SimplifiedInterpolationRewriter().Visit(root)!;
        root = new DeclarationBodyRewriter(formatOptions.ExpressionBodies).Visit(root)!;
        root = new ParenthesesRewriter(formatOptions.Parentheses).Visit(root)!;
        if (formatOptions.Expressions.PreferSimpleUsingStatement)
            root = new SimpleUsingRewriter().Visit(root)!;
        document = document.WithSyntaxRoot(root);
        if (formatOptions.Expressions.PreferIsPatternOverStringCast || formatOptions.Expressions.PreferIsPatternOverStringAsNullCheck)
        {
            (SemanticModel model, SyntaxNode semanticRoot) = await GetContext(document);
            root = new PatternCastRewriter(model, formatOptions.Expressions).Visit(semanticRoot)!;
            document = document.WithSyntaxRoot(root);
        }
        if (formatOptions.Expressions.PreferIntegerFieldObjectInitializer || formatOptions.Expressions.PreferListIntegerCollectionInitializer)
        {
            (SemanticModel model, SyntaxNode semanticRoot) = await GetContext(document);
            root = new InitializerMergeRewriter(model, formatOptions.Expressions).Visit(semanticRoot)!;
            document = document.WithSyntaxRoot(root);
        }
        if (formatOptions.Expressions.PreferTupleSwapForIntegers || formatOptions.Expressions.PreferInlineIntegerOutVariable || formatOptions.Expressions.PreferIntegerSwitchExpression)
        {
            (SemanticModel model, SyntaxNode semanticRoot) = await GetContext(document);
            root = new BlockStyleRewriter(model, formatOptions.Expressions).Visit(semanticRoot)!;
            document = document.WithSyntaxRoot(root);
        }
        if (formatOptions.Expressions.PreferIntegerOrPattern || formatOptions.Expressions.PreferStaticMethodGroup)
        {
            (SemanticModel model, SyntaxNode semanticRoot) = await GetContext(document);
            root = new PatternAndMethodGroupRewriter(model, formatOptions.Expressions).Visit(semanticRoot)!;
            document = document.WithSyntaxRoot(root);
        }
        if (formatOptions.Expressions.PreferIfOverBooleanConditionalAssignment || formatOptions.Expressions.PreferExplicitTupleElementNames ||
            formatOptions.Expressions.DiscardUnusedInvocationResults || formatOptions.Expressions.DiscardUnreadLocalAssignments ||
            formatOptions.Expressions.PreferNullConditionalForStringLength || formatOptions.Expressions.PreferIndexForLastStringCharacter ||
            formatOptions.Expressions.PreferRangeForLiteralSubstring)
        {
            (SemanticModel model, SyntaxNode semanticRoot) = await GetContext(document);
            root = new ConservativeSemanticRewriter(model, formatOptions.Expressions).Visit(semanticRoot)!;
        }
        root = ApplyBasicCleaning(root);
        document = document.WithSyntaxRoot(root);
        document = await ApplySemanticRewritersAsync(document, formatOptions);
        root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException();
        root = ApplySyntacticRewriters(root, formatOptions);
        if (formatOptions.Whitespace.HasPreservation())
            root = TriviaPreservation.Restore(root!, formatOptions.Whitespace);

        root = IndentationRewriter.Apply(root!, formatOptions.Whitespace);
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

        if (options.ExpressionBodies.PreferSimplePropertyAccessors)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new SimplePropertyAccessorRewriter(model).Visit(root)!);
        }

        if (options.Expressions.PreferStaticLiteralLambdas || options.Expressions.PreferCoalesceForNullParameter || options.Expressions.PreferUnboundGenericInNameof)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new AdditionalSemanticStylesRewriter(model, options.Expressions).Visit(root)!);
        }

        if (options.Expressions.PreferImplicitLambdaParameters)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new ImplicitLambdaParameterRewriter(model).Visit(root)!);
        }

        if (options.ExpressionBodies.UseExpressionLambdas)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new LambdaBodyRewriter(model).Visit(root)!);
        }

        if (options.Expressions.PreferSimpleDefaultExpression)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new SimpleDefaultExpressionRewriter(model).Visit(root)!);
        }

        if (options.Expressions.PreferNullPatternOverReferenceEquals)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new ReferenceEqualsNullRewriter(model).Visit(root)!);
        }

        if (options.Expressions.PreferSimplifiedBooleanExpressions)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new SimplifiedBooleanRewriter(model).Visit(root)!);
        }

        if (options.Qualification.OmitThisForFields || options.Qualification.OmitThisForProperties ||
            options.Qualification.OmitThisForMethods || options.Qualification.OmitThisForEvents)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new ThisQualificationRewriter(model, options.Qualification).Visit(root)!);
        }

        if (options.PredefinedTypes.PreferKeywordsInDeclarations || options.PredefinedTypes.PreferKeywordsInMemberAccess)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new PredefinedTypeRewriter(model, options.PredefinedTypes).Visit(root)!);
        }

        if (options.Expressions.PreferTargetTypedNew)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new TargetTypedNewRewriter(model).Visit(root)!);
        }

        if (options.Expressions.PreferCompoundAssignment)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new CompoundAssignmentRewriter(model).Visit(root)!);
        }

        if (options.Modifiers.PreferReadonlyUnmodifiedPrivateIntegerFields)
        {
            (SemanticModel model, SyntaxNode root) = await GetContext(document);
            document = document.WithSyntaxRoot(new PrivateReadonlyFieldRewriter(model).Visit(root)!);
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
        if (options.Expressions.PreferNotPattern)
        {
            root = new PreferNotPatternRewriter().Visit(root);
        }
        root = new CallChainRewriter(options.CallChain).Visit(root);

        root = new StructuralSpacingRewriter().Visit(root);
        root = new VerticalRhythmRewriter(options.Spacing).Visit(root);

        if (options.Usings.Sort == UsingSortOrder.Alphabetical)
        {
            root = new UsingSorterRewriter().Visit(root);
        }

        root = new TrailingTriviaTrimmer().Visit(root);
        root = new TokenSpacingCleanupRewriter().Visit(root);
        root = new PatternSpacingRewriter().Visit(root);
        if (options.Whitespace.CompactCollectionExpressionSpacing)
            root = new CollectionSpacingRewriter().Visit(root);
        if (options.Spacing.IndentLabelsOneLevelLess)
            root = new LabelIndentRewriter().Visit(root);
        return options.Whitespace.LineEndings switch
        {
            LineEndingStyle.Lf => new LineEndingRewriter("\n").Visit(root),
            LineEndingStyle.Crlf => new LineEndingRewriter("\r\n").Visit(root),
            _ => root
        };
    }
}