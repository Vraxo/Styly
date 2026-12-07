using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Core;

namespace Styly.JsInterop;

/// <summary>
/// Fixes BL0016 ("JS interop call is not guarded with a try/catch block") by wrapping
/// standalone JS interop expression statements in
/// <c>try { ... } catch (JSDisconnectedException) { }</c>.
///
/// Only <c>Microsoft.JSInterop.JSDisconnectedException</c> is caught: it means the
/// circuit (Blazor Server), web view (Blazor Hybrid) or window (Photino) is already gone,
/// so there is nothing left to update. Real JavaScript errors (<c>JSException</c>) and
/// other failures still propagate to the caller. The upstream BL0016 code fix instead
/// catches (and silently swallows) all <c>Exception</c>s, which would hide those bugs.
///
/// A call is only wrapped when the code already discards its result, i.e. the invocation
/// (possibly awaited, or assigned to a discard) is the whole expression statement. Calls
/// whose result is used - assignments, returns, arguments, conditions - are left alone,
/// because swallowing a disconnect there would require inventing a fallback value.
///
/// Detection mirrors the BL0016 analyzer: the semantic model is asked whether the invoked
/// method lives on (or is an extension method for) Microsoft.JSInterop.IJSRuntime,
/// IJSInProcessRuntime, IJSObjectReference or IJSInProcessObjectReference. Styly's
/// formatting workspace only references the runtime assemblies, so in a real Blazor
/// project those types usually do not resolve; for that case a conservative syntactic
/// fallback applies (<c>InvokeVoidAsync</c> by name, <c>InvokeAsync</c> only when the
/// receiver looks like a JS runtime). A call already inside a try block with a catch
/// clause, in the same lambda / local function, is never wrapped again.
/// </summary>
internal class JsInteropGuardRewriter : CSharpSyntaxRewriter
{
    private static readonly string[] JsInteropTypeNames =
    [
        "Microsoft.JSInterop.IJSRuntime",
        "Microsoft.JSInterop.IJSInProcessRuntime",
        "Microsoft.JSInterop.IJSObjectReference",
        "Microsoft.JSInterop.IJSInProcessObjectReference"
    ];

    private static readonly string[] JsInteropExtensionTypeNames =
    [
        "Microsoft.JSInterop.JSRuntimeExtensions",
        "Microsoft.JSInterop.JSObjectReferenceExtensions",
        "Microsoft.JSInterop.JSInProcessRuntimeExtensions",
        "Microsoft.JSInterop.JSInProcessObjectReferenceExtensions"
    ];

    private readonly SemanticModel _semanticModel;
    private bool _hasJsInteropUsing;

    public JsInteropGuardRewriter(SemanticModel semanticModel)
    {
        _semanticModel = semanticModel;
    }

    public override SyntaxNode? VisitCompilationUnit(CompilationUnitSyntax node)
    {
        _hasJsInteropUsing = node.DescendantNodes().OfType<UsingDirectiveSyntax>()
            .Any(u => u.Alias is null && u.Name?.ToString() == "Microsoft.JSInterop");

        return base.VisitCompilationUnit(node);
    }

    public override SyntaxNode? VisitExpressionStatement(ExpressionStatementSyntax node)
    {
        bool shouldWrap = node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
            .Any(invocation => IsStandalone(invocation, node)
                && !IsGuarded(invocation)
                && IsJsInteropInvocation(invocation));

        SyntaxNode? visited = base.VisitExpressionStatement(node);

        return shouldWrap && visited is ExpressionStatementSyntax statement
            ? WrapInTryCatch(statement)
            : visited;
    }

    private bool IsJsInteropInvocation(InvocationExpressionSyntax invocation)
    {
        SymbolInfo symbolInfo = _semanticModel.GetSymbolInfo(invocation);

        if (symbolInfo.Symbol is IMethodSymbol method
            && method.ContainingType is { } containingType
            && containingType.TypeKind != TypeKind.Error)
        {
            // The call resolved, so the semantic model is authoritative.
            if (method.Name is not ("InvokeAsync" or "InvokeVoidAsync" or "Invoke"))
            {
                return false;
            }

            if (IsJsInteropType(containingType))
            {
                return true;
            }

            return JsInteropExtensionTypeNames.Contains(containingType.ToDisplayString())
                && HasJsInteropReceiver(invocation);
        }

        // The semantic model could not resolve the call (Styly's workspace has no
        // Microsoft.JSInterop reference). Fall back to the method name.
        return IsJsInteropByName(invocation);
    }

    private static bool IsJsInteropType(ITypeSymbol type)
    {
        return JsInteropTypeNames.Contains(type.ToDisplayString())
            || type.AllInterfaces.Any(i => JsInteropTypeNames.Contains(i.ToDisplayString()));
    }

    private bool HasJsInteropReceiver(InvocationExpressionSyntax invocation)
    {
        // Instance-style extension call: runtime.InvokeVoidAsync(...)
        // The receiver is the expression on the left of the member access, unless
        // that expression is a type name (static-style call), in which case the
        // receiver is the first argument:
        // JSRuntimeExtensions.InvokeVoidAsync(runtime, ...)
        if (invocation.Expression is MemberAccessExpressionSyntax memberAccess
            && _semanticModel.GetSymbolInfo(memberAccess.Expression).Symbol is not INamedTypeSymbol
            && _semanticModel.GetTypeInfo(memberAccess.Expression).Type is { } receiverType
            && IsJsInteropType(receiverType))
        {
            return true;
        }

        return invocation.ArgumentList.Arguments.Count > 0
            && _semanticModel.GetTypeInfo(invocation.ArgumentList.Arguments[0].Expression).Type is { } firstArgumentType
            && IsJsInteropType(firstArgumentType);
    }

    private static bool IsJsInteropByName(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return false;
        }

        // InvokeVoidAsync only exists on the JS interop APIs, so the name alone is a
        // reliable signal even when the types do not resolve. InvokeAsync is also used
        // by ComponentBase/Dispatcher, so require a JS-looking receiver there.
        return memberAccess.Name.Identifier.ValueText switch
        {
            "InvokeVoidAsync" => true,
            "InvokeAsync" => memberAccess.Expression.ToString().Contains("js", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    // Mirrors the analyzer: a call is guarded when an enclosing try block with at
    // least one catch clause contains it. The search stops at lambda, local
    // function and member boundaries - a try around the method that declares a
    // lambda does not guard a call inside that lambda.
    private static bool IsGuarded(SyntaxNode invocation)
    {
        SyntaxNode? previous = invocation;
        SyntaxNode? current = invocation.Parent;

        while (current is not null)
        {
            switch (current)
            {
                case TryStatementSyntax tryStatement when tryStatement.Catches.Count > 0 && previous == tryStatement.Block:
                    return true;
                case AnonymousFunctionExpressionSyntax:
                case LocalFunctionStatementSyntax:
                case MethodDeclarationSyntax:
                case ConstructorDeclarationSyntax:
                case AccessorDeclarationSyntax:
                case PropertyDeclarationSyntax:
                case IndexerDeclarationSyntax:
                case GlobalStatementSyntax:
                case CompilationUnitSyntax:
                    return false;
                default:
                    break;
            }

            previous = current;
            current = current.Parent;
        }

        return false;
    }

    // Only a call whose value is discarded may be wrapped: swallowing a disconnect
    // around an assignment/return/argument would require inventing a fallback value.
    private static bool IsStandalone(InvocationExpressionSyntax invocation, ExpressionStatementSyntax statement)
    {
        SyntaxNode? current = invocation;

        while (current is not null && current != statement)
        {
            current = current.Parent;

            if (current is null || current == statement)
            {
                return current == statement;
            }

            bool allowed = current switch
            {
                AwaitExpressionSyntax => true,
                ParenthesizedExpressionSyntax => true,
                ConditionalAccessExpressionSyntax => true,
                PostfixUnaryExpressionSyntax => true, // null-forgiving !
                AssignmentExpressionSyntax assignment => assignment.Left is IdentifierNameSyntax { Identifier.ValueText: "_" },
                _ => false
            };

            if (!allowed)
            {
                return false;
            }
        }

        return false;
    }

    private TryStatementSyntax WrapInTryCatch(ExpressionStatementSyntax statement)
    {
        SyntaxTriviaList leadingTrivia = statement.GetLeadingTrivia();
        SyntaxTriviaList trailingTrivia = statement.GetTrailingTrivia();

        SyntaxTrivia eol = leadingTrivia.FirstOrDefault(t => t.IsKind(SyntaxKind.EndOfLineTrivia));
        if (eol == default)
        {
            eol = SyntaxFactory.EndOfLine("\n");
        }

        string indent = GetIndent(leadingTrivia);
        SyntaxTriviaList indentList = SyntaxFactory.TriviaList(SyntaxFactory.Whitespace(indent));
        SyntaxTriviaList innerIndentList = SyntaxFactory.TriviaList(SyntaxFactory.Whitespace(indent + "    "));
        SyntaxTriviaList eolList = SyntaxFactory.TriviaList(eol);

        // The simple name only resolves when the file already imports the namespace;
        // otherwise qualify it so the generated code always compiles.
        string exceptionTypeName = _hasJsInteropUsing
            ? "JSDisconnectedException"
            : "Microsoft.JSInterop.JSDisconnectedException";

        ExpressionStatementSyntax innerStatement = statement
            .WithLeadingTrivia(innerIndentList)
            .WithTrailingTrivia(eolList);

        BlockSyntax tryBlock = SyntaxFactory.Block(SyntaxFactory.SingletonList<StatementSyntax>(innerStatement))
            .WithOpenBraceToken(SyntaxFactory.Token(indentList, SyntaxKind.OpenBraceToken, eolList))
            .WithCloseBraceToken(SyntaxFactory.Token(indentList, SyntaxKind.CloseBraceToken, eolList));

        BlockSyntax catchBlock = SyntaxFactory.Block()
            .WithOpenBraceToken(SyntaxFactory.Token(indentList, SyntaxKind.OpenBraceToken, eolList))
            .WithCloseBraceToken(SyntaxFactory.Token(indentList, SyntaxKind.CloseBraceToken, SyntaxTriviaList.Empty));

        CatchClauseSyntax catchClause = SyntaxFactory.CatchClause()
            .WithCatchKeyword(SyntaxFactory.Token(indentList, SyntaxKind.CatchKeyword, SyntaxFactory.TriviaList(SyntaxFactory.Space)))
            .WithDeclaration(SyntaxFactory.CatchDeclaration(SyntaxFactory.ParseTypeName(exceptionTypeName))
                .WithCloseParenToken(SyntaxFactory.Token(SyntaxTriviaList.Empty, SyntaxKind.CloseParenToken, eolList)))
            .WithBlock(catchBlock);

        TryStatementSyntax tryStatement = SyntaxFactory.TryStatement(
                tryBlock,
                SyntaxFactory.SingletonList(catchClause),
                null)
            .WithTryKeyword(SyntaxFactory.Token(leadingTrivia, SyntaxKind.TryKeyword, eolList))
            .WithTrailingTrivia(trailingTrivia);

        foreach (string annotationKind in new[]
        {
            LayoutAnnotator.PreserveBlankLineAnnotationKind,
            LayoutAnnotator.SingleLineAnnotationKind,
            LayoutAnnotator.MultiLineCallChainAnnotationKind,
        })
        {
            foreach (SyntaxAnnotation annotation in statement.GetAnnotations(annotationKind))
            {
                tryStatement = tryStatement.WithAdditionalAnnotations(annotation);
            }
        }

        return tryStatement;
    }

    private static string GetIndent(SyntaxTriviaList leadingTrivia)
    {
        string indent = string.Empty;

        foreach (SyntaxTrivia trivia in leadingTrivia)
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                indent = string.Empty;
            }
            else if (trivia.IsKind(SyntaxKind.WhitespaceTrivia))
            {
                indent = trivia.ToString();
            }
        }

        return indent;
    }
}
