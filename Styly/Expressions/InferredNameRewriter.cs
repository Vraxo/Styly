using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Removes redundant explicit tuple and anonymous member names in conservative cases.</summary>
internal sealed class InferredNameRewriter(ExpressionOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitAnonymousObjectMemberDeclarator(AnonymousObjectMemberDeclaratorSyntax node)
    {
        if (!options.PreferInferredAnonymousTypeMemberNames || node.NameEquals is null ||
            node.Expression is not IdentifierNameSyntax expression ||
            node.NameEquals.Name.Identifier.ValueText != expression.Identifier.ValueText || !IsSafe(node))
        {
            return base.VisitAnonymousObjectMemberDeclarator(node);
        }

        return node.WithNameEquals(null)
            .WithExpression(expression.WithoutLeadingTrivia())
            .WithLeadingTrivia(node.GetLeadingTrivia());
    }

    public override SyntaxNode? VisitTupleExpression(TupleExpressionSyntax node)
    {
        TupleExpressionSyntax visited = (TupleExpressionSyntax)base.VisitTupleExpression(node)!;
        if (!options.PreferInferredTupleNames)
        {
            return visited;
        }

        // Other expressions (such as member access or conditional access) can also
        // infer names. Do not remove any explicit name unless every unnamed sibling
        // is a simple identifier whose inferred name we can account for.
        if (visited.Arguments.Any(a => a.NameColon is null && a.Expression is not IdentifierNameSyntax))
        {
            return visited;
        }

        // Only rewrite when inferred names are unique and not tuple-reserved names.
        // This avoids silently losing a name when another element has the same name.
        var names = visited.Arguments.Select(a => a.NameColon?.Name.Identifier.ValueText ??
            (a.Expression as IdentifierNameSyntax)?.Identifier.ValueText).ToArray();
        SeparatedSyntaxList<ArgumentSyntax> arguments = visited.Arguments;
        for (int i = 0; i < visited.Arguments.Count; i++)
        {
            ArgumentSyntax argument = arguments[i];
            if (argument.NameColon is null || argument.Expression is not IdentifierNameSyntax expression ||
                argument.NameColon.Name.Identifier.ValueText != expression.Identifier.ValueText || !IsSafe(argument))
            {
                continue;
            }

            string name = expression.Identifier.ValueText;
            if (IsReserved(name) || names.Count(n => string.Equals(n, name, StringComparison.Ordinal)) != 1)
            {
                continue;
            }

            ArgumentSyntax replacement = argument.WithNameColon(null)
                .WithExpression(expression.WithoutLeadingTrivia())
                .WithLeadingTrivia(argument.GetLeadingTrivia());
            arguments = arguments.Replace(argument, replacement);
        }
        return visited.WithArguments(arguments);
    }

    private static bool IsReserved(string name)
    {
        return name is "_" or "Rest" or "ToString" or "Equals" or "GetHashCode" or "Deconstruct" ||
        (name.StartsWith("Item", StringComparison.Ordinal) && name.Length > 4 && name[4..].All(char.IsDigit));
    }

    private static bool IsSafe(SyntaxNode node)
    {
        return !node.ContainsDirectives &&
        !node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
