using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Rewrites small contiguous statement patterns with semantic checks.</summary>
internal sealed class BlockStyleRewriter(SemanticModel model, ExpressionOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitBlock(BlockSyntax node)
    {
        var visited = (BlockSyntax)base.VisitBlock(node)!;
        var original = node.Statements;
        var output = new List<StatementSyntax>();
        for (int i = 0; i < original.Count; i++)
        {
            if (options.PreferTupleSwapForIntegers && i + 2 < original.Count && TrySwap(original[i], original[i + 1], original[i + 2], out StatementSyntax? swap))
            {
                output.Add(swap!.WithLeadingTrivia(visited.Statements[i].GetLeadingTrivia()).WithTrailingTrivia(visited.Statements[i + 2].GetTrailingTrivia()));
                i += 2; continue;
            }
            if (options.PreferInlineIntegerOutVariable && i + 1 < original.Count && TryInlineOut(original[i], original[i + 1], out StatementSyntax? inline))
            {
                output.Add(inline!.WithLeadingTrivia(visited.Statements[i].GetLeadingTrivia()).WithTrailingTrivia(visited.Statements[i + 1].GetTrailingTrivia()));
                i++; continue;
            }
            if (options.PreferIntegerSwitchExpression && TrySwitch(original[i], out StatementSyntax? switchExpression))
            {
                output.Add(switchExpression!.WithTriviaFrom(visited.Statements[i])); continue;
            }
            output.Add(visited.Statements[i]);
        }
        return visited.WithStatements(SyntaxFactory.List(output));
    }

    private bool TrySwap(StatementSyntax first, StatementSyntax second, StatementSyntax third, out StatementSyntax? replacement)
    {
        replacement = null;
        if (!Safe(first) || !Safe(second) || !Safe(third) || !UncapturedMethod(first) ||
            first is not LocalDeclarationStatementSyntax { Declaration: { Type: PredefinedTypeSyntax type, Variables.Count: 1 } declaration } || !type.Keyword.IsKind(SyntaxKind.IntKeyword) ||
            declaration.Variables[0] is not { Initializer.Value: IdentifierNameSyntax x } temp ||
            second is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: IdentifierNameSyntax x2, Right: IdentifierNameSyntax y } } ||
            third is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: IdentifierNameSyntax y2, Right: IdentifierNameSyntax tempUse } } ||
            model.GetDeclaredSymbol(temp) is not ILocalSymbol temporary ||
            model.GetSymbolInfo(x).Symbol is not ISymbol xSymbol || !IntVariable(xSymbol) ||
            model.GetSymbolInfo(y).Symbol is not ISymbol ySymbol || !IntVariable(ySymbol) || SymbolEqualityComparer.Default.Equals(xSymbol, ySymbol) ||
            !SymbolEqualityComparer.Default.Equals(xSymbol, model.GetSymbolInfo(x2).Symbol) || !SymbolEqualityComparer.Default.Equals(ySymbol, model.GetSymbolInfo(y2).Symbol) ||
            !SymbolEqualityComparer.Default.Equals(temporary, model.GetSymbolInfo(tempUse).Symbol) ||
            first.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not MethodDeclarationSyntax method ||
            method.DescendantNodes().OfType<IdentifierNameSyntax>().Count(n => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n).Symbol, temporary)) != 1)
        {
            return false;
        }

        replacement = SyntaxFactory.ParseStatement($"({x.Identifier.Text}, {y.Identifier.Text}) = ({y.Identifier.Text}, {x.Identifier.Text});");
        return !replacement.ContainsDiagnostics;
    }

    private bool TryInlineOut(StatementSyntax first, StatementSyntax second, out StatementSyntax? replacement)
    {
        replacement = null;
        if (!Safe(first) || !Safe(second) || first is not LocalDeclarationStatementSyntax { Declaration: { Type: PredefinedTypeSyntax type, Variables.Count: 1 } declaration } ||
            !type.Keyword.IsKind(SyntaxKind.IntKeyword) || declaration.Variables[0] is not { Initializer: null } variable || variable.Identifier.ValueText == "_" ||
            second is not ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 } invocation } statement ||
            invocation.ArgumentList.Arguments[0] is not { RefKindKeyword.RawKind: (int)SyntaxKind.OutKeyword, Expression: IdentifierNameSyntax identifier } argument ||
            model.GetDeclaredSymbol(variable) is not ILocalSymbol local || !SymbolEqualityComparer.Default.Equals(local, model.GetSymbolInfo(identifier).Symbol) ||
            model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Parameters.Length: 1 } method || method.Parameters[0].RefKind != RefKind.Out ||
            method.Parameters[0].Type.SpecialType != SpecialType.System_Int32)
        {
            return false;
        }

        var declarationExpression = SyntaxFactory.DeclarationExpression(type.WithoutTrivia(), SyntaxFactory.SingleVariableDesignation(variable.Identifier.WithLeadingTrivia(default(SyntaxTriviaList)).WithTrailingTrivia(default(SyntaxTriviaList))));
        replacement = statement.ReplaceNode(argument, argument.WithExpression(declarationExpression));
        return true;
    }

    private bool TrySwitch(StatementSyntax statement, out StatementSyntax? replacement)
    {
        replacement = null;
        if (!Safe(statement) || statement is not SwitchStatementSyntax { Expression: IdentifierNameSyntax input, Sections.Count: 2 } s ||
            s.Parent is not BlockSyntax block || block.Parent is not MethodDeclarationSyntax method ||
            model.GetDeclaredSymbol(method)?.ReturnType.SpecialType != SpecialType.System_Int32 ||
            model.GetSymbolInfo(input).Symbol is not IParameterSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Int32 } ||
            s.Sections[0] is not { Labels.Count: 1, Statements.Count: 1 } first || first.Labels[0] is not CaseSwitchLabelSyntax { Value: LiteralExpressionSyntax constant } ||
            first.Statements[0] is not ReturnStatementSyntax { Expression: LiteralExpressionSyntax a } ||
            s.Sections[1] is not { Labels.Count: 1, Statements.Count: 1 } second || second.Labels[0] is not DefaultSwitchLabelSyntax ||
            second.Statements[0] is not ReturnStatementSyntax { Expression: LiteralExpressionSyntax b } ||
            !IntConstant(constant) || !IntConstant(a) || !IntConstant(b))
        {
            return false;
        }

        replacement = SyntaxFactory.ParseStatement($"return {input.WithoutTrivia()} switch {{ {constant.WithoutTrivia()} => {a.WithoutTrivia()}, _ => {b.WithoutTrivia()} }};");
        return !replacement.ContainsDiagnostics;
    }

    private bool IntConstant(ExpressionSyntax e)
    {
        return model.GetConstantValue(e) is { HasValue: true, Value: int };
    }

    private static bool IntVariable(ISymbol s)
    {
        return s is ILocalSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Int32 } or IParameterSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Int32 };
    }

    private static bool UncapturedMethod(SyntaxNode n)
    {
        return n.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { Body: { } body } && !body.DescendantNodes().Any(x => x is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }

    private static bool Safe(SyntaxNode n)
    {
        return !n.ContainsDirectives && !n.DescendantTrivia().Concat(n.GetLeadingTrivia()).Concat(n.GetTrailingTrivia()).Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
