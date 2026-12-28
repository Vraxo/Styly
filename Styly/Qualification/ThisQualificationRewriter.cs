using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Qualification;

/// <summary>Removes this only when speculative binding resolves to the same symbol.</summary>
internal sealed class ThisQualificationRewriter(SemanticModel model, QualificationOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
    {
        if (node.Expression is not ThisExpressionSyntax || node.ContainsDirectives ||
            node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return base.VisitMemberAccessExpression(node);
        }

        SimpleNameSyntax candidate = node.Name.WithoutTrivia();
        ISymbol? original;
        ISymbol? replacement;
        if (node.Parent is InvocationExpressionSyntax invocation && invocation.Expression == node)
        {
            original = model.GetSymbolInfo(invocation).Symbol;
            replacement = model.GetSpeculativeSymbolInfo(invocation.SpanStart,
                invocation.WithExpression(candidate), SpeculativeBindingOption.BindAsExpression).Symbol;
        }
        else
        {
            original = model.GetSymbolInfo(node).Symbol;
            replacement = model.GetSpeculativeSymbolInfo(node.SpanStart, candidate,
                SpeculativeBindingOption.BindAsExpression).Symbol;
        }

        if (original is null || replacement is null || !SymbolEqualityComparer.Default.Equals(original, replacement))
        {
            return base.VisitMemberAccessExpression(node);
        }

        bool enabled = original switch
        {
            IFieldSymbol => options.OmitThisForFields,
            IPropertySymbol => options.OmitThisForProperties,
            IMethodSymbol => options.OmitThisForMethods,
            IEventSymbol => options.OmitThisForEvents,
            _ => false
        };
        return enabled ? candidate.WithTriviaFrom(node) : base.VisitMemberAccessExpression(node);
    }
}
