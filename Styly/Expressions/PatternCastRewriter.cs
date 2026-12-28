using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Combines safe string type tests and casts into declaration patterns.</summary>
internal sealed class PatternCastRewriter(SemanticModel model, ExpressionOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitBlock(BlockSyntax node)
    {
        var visited = (BlockSyntax)base.VisitBlock(node)!;
        var output = new List<StatementSyntax>();
        for (int i = 0; i < node.Statements.Count; i++)
        {
            if (options.PreferIsPatternOverStringAsNullCheck && i + 1 < node.Statements.Count &&
                TryAs(node.Statements[i], node.Statements[i + 1], out IfStatementSyntax? combined))
            {
                var visitedIf = (IfStatementSyntax)visited.Statements[i + 1];
                output.Add(visitedIf.WithCondition(combined!.Condition).WithLeadingTrivia(visited.Statements[i].GetLeadingTrivia()).WithTrailingTrivia(visitedIf.GetTrailingTrivia()));
                i++; continue;
            }
            if (options.PreferIsPatternOverStringCast && TryCast(node.Statements[i], out IfStatementSyntax? cast))
            {
                var visitedIf = (IfStatementSyntax)visited.Statements[i];
                var visitedBody = (BlockSyntax)visitedIf.Statement;
                output.Add(visitedIf.WithCondition(cast!.Condition).WithStatement(visitedBody.WithStatements(visitedBody.Statements.RemoveAt(0)))); continue;
            }
            output.Add(visited.Statements[i]);
        }
        return visited.WithStatements(SyntaxFactory.List(output));
    }

    private bool TryCast(StatementSyntax statement, out IfStatementSyntax? replacement)
    {
        replacement = null;
        if (!Safe(statement) || !Uncaptured(statement) || statement is not IfStatementSyntax { Statement: BlockSyntax { Statements.Count: > 0 } block } ifStatement ||
            !TryStringTypeTest(ifStatement.Condition, out IdentifierNameSyntax? input) ||
            block.Statements[0] is not LocalDeclarationStatementSyntax declaration || !TryStringVariable(declaration, out VariableDeclaratorSyntax? variable) ||
            variable!.Initializer?.Value is not CastExpressionSyntax { Type: PredefinedTypeSyntax type, Expression: IdentifierNameSyntax castInput } ||
            !type.Keyword.IsKind(SyntaxKind.StringKeyword) || !SameObjectParameter(input!, castInput) ||
            model.GetDeclaredSymbol(variable) is not ILocalSymbol local || !NoNameCollisions(statement, variable, local))
        {
            return false;
        }

        var condition = SyntaxFactory.ParseExpression($"{input!.Identifier.Text} is string {variable.Identifier.Text}");
        replacement = ifStatement.WithCondition(condition).WithStatement(block.WithStatements(block.Statements.RemoveAt(0)));
        return !condition.ContainsDiagnostics;
    }

    private bool TryAs(StatementSyntax first, StatementSyntax second, out IfStatementSyntax? replacement)
    {
        replacement = null;
        if (!Safe(first) || !Safe(second) || !Uncaptured(first) || first is not LocalDeclarationStatementSyntax declaration || !TryStringVariable(declaration, out VariableDeclaratorSyntax? variable) ||
            variable!.Initializer?.Value is not BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression, Left: IdentifierNameSyntax input, Right: PredefinedTypeSyntax type } ||
            !type.Keyword.IsKind(SyntaxKind.StringKeyword) || model.GetSymbolInfo(input).Symbol is not IParameterSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Object } ||
            second is not IfStatementSyntax ifStatement || ifStatement.Condition is not IsPatternExpressionSyntax
            { Expression: IdentifierNameSyntax test, Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } } ||
            model.GetDeclaredSymbol(variable) is not ILocalSymbol local || !SymbolEqualityComparer.Default.Equals(local, model.GetSymbolInfo(test).Symbol) ||
            !NoNameCollisions(first, variable, local) || first.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not MethodDeclarationSyntax method ||
            method.DescendantNodes().OfType<IdentifierNameSyntax>().Where(n => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n).Symbol, local))
                .Any(n => n != test && !ifStatement.Statement.Span.Contains(n.Span)))
        {
            return false;
        }

        var condition = SyntaxFactory.ParseExpression($"{input.Identifier.Text} is string {variable.Identifier.Text}");
        replacement = ifStatement.WithCondition(condition);
        return !condition.ContainsDiagnostics;
    }

    private static bool TryStringVariable(LocalDeclarationStatementSyntax declaration, out VariableDeclaratorSyntax? variable)
    {
        variable = null;
        if (declaration.Modifiers.Count != 0 || declaration.UsingKeyword != default || declaration.AwaitKeyword != default ||
            declaration.Declaration.Type is not PredefinedTypeSyntax type || !type.Keyword.IsKind(SyntaxKind.StringKeyword) || declaration.Declaration.Variables.Count != 1)
        {
            return false;
        }

        variable = declaration.Declaration.Variables[0];
        return variable.Identifier.ValueText != "_";
    }

    private static bool TryStringTypeTest(ExpressionSyntax condition, out IdentifierNameSyntax? input)
    {
        input = condition switch
        {
            IsPatternExpressionSyntax { Expression: IdentifierNameSyntax id, Pattern: TypePatternSyntax { Type: PredefinedTypeSyntax type } } when type.Keyword.IsKind(SyntaxKind.StringKeyword) => id,
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression, Left: IdentifierNameSyntax id, Right: PredefinedTypeSyntax type } when type.Keyword.IsKind(SyntaxKind.StringKeyword) => id,
            _ => null
        };
        return input is not null;
    }

    private bool SameObjectParameter(IdentifierNameSyntax a, IdentifierNameSyntax b)
    {
        return model.GetSymbolInfo(a).Symbol is IParameterSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Object } p &&
        SymbolEqualityComparer.Default.Equals(p, model.GetSymbolInfo(b).Symbol);
    }

    private bool NoNameCollisions(SyntaxNode node, VariableDeclaratorSyntax declaration, ILocalSymbol local)
    {
        if (node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not MethodDeclarationSyntax method)
        {
            return false;
        }

        string name = declaration.Identifier.ValueText;
        int nameTokens = method.DescendantTokens().Count(t => t.IsKind(SyntaxKind.IdentifierToken) && t.ValueText == name);
        int uses = method.DescendantNodes().OfType<IdentifierNameSyntax>().Count(n => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n).Symbol, local));
        return nameTokens == uses + 1;
    }
    private static bool Uncaptured(SyntaxNode n)
    {
        return n.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { Body: { } body } &&
        !body.DescendantNodes().Any(x => x is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }

    private static bool Safe(SyntaxNode n)
    {
        return !n.ContainsDirectives && !n.DescendantTrivia().Concat(n.GetLeadingTrivia()).Concat(n.GetTrailingTrivia())
            .Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
