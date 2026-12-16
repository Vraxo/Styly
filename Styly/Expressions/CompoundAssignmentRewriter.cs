using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Uses compound assignment for a narrow, semantically resolved integral case.</summary>
internal sealed class CompoundAssignmentRewriter(SemanticModel model) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitAssignmentExpression(AssignmentExpressionSyntax node)
    {
        if (!node.IsKind(SyntaxKind.SimpleAssignmentExpression) || node.Left is not IdentifierNameSyntax left ||
            node.Right is not BinaryExpressionSyntax binary || binary.Left is not IdentifierNameSyntax read ||
            node.ContainsDirectives || node.DescendantTrivia().Any(t =>
                !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
            return base.VisitAssignmentExpression(node);

        SyntaxKind? assignment = binary.Kind() switch
        {
            SyntaxKind.AddExpression => SyntaxKind.AddAssignmentExpression,
            SyntaxKind.SubtractExpression => SyntaxKind.SubtractAssignmentExpression,
            SyntaxKind.MultiplyExpression => SyntaxKind.MultiplyAssignmentExpression,
            SyntaxKind.DivideExpression => SyntaxKind.DivideAssignmentExpression,
            SyntaxKind.ModuloExpression => SyntaxKind.ModuloAssignmentExpression,
            SyntaxKind.BitwiseAndExpression => SyntaxKind.AndAssignmentExpression,
            SyntaxKind.BitwiseOrExpression => SyntaxKind.OrAssignmentExpression,
            SyntaxKind.ExclusiveOrExpression => SyntaxKind.ExclusiveOrAssignmentExpression,
            _ => null
        };
        SyntaxKind? token = binary.Kind() switch
        {
            SyntaxKind.AddExpression => SyntaxKind.PlusEqualsToken,
            SyntaxKind.SubtractExpression => SyntaxKind.MinusEqualsToken,
            SyntaxKind.MultiplyExpression => SyntaxKind.AsteriskEqualsToken,
            SyntaxKind.DivideExpression => SyntaxKind.SlashEqualsToken,
            SyntaxKind.ModuloExpression => SyntaxKind.PercentEqualsToken,
            SyntaxKind.BitwiseAndExpression => SyntaxKind.AmpersandEqualsToken,
            SyntaxKind.BitwiseOrExpression => SyntaxKind.BarEqualsToken,
            SyntaxKind.ExclusiveOrExpression => SyntaxKind.CaretEqualsToken,
            _ => null
        };
        if (assignment is null || token is null)
            return base.VisitAssignmentExpression(node);

        ISymbol? target = model.GetSymbolInfo(left).Symbol;
        ISymbol? readSymbol = model.GetSymbolInfo(read).Symbol;
        ITypeSymbol? type = model.GetTypeInfo(left).Type;
        ITypeSymbol? rightType = model.GetTypeInfo(binary.Right).Type;
        if (target is not (ILocalSymbol or IParameterSymbol) || !SymbolEqualityComparer.Default.Equals(target, readSymbol) ||
            type?.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64) ||
            !SymbolEqualityComparer.Default.Equals(type, rightType))
            return base.VisitAssignmentExpression(node);

        return SyntaxFactory.AssignmentExpression(assignment.Value, left,
                SyntaxFactory.Token(token.Value).WithTrailingTrivia(SyntaxFactory.Space),
                binary.Right.WithoutLeadingTrivia())
            .WithTriviaFrom(node);
    }
}
