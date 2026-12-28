using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Small semantic rewrites applied before whitespace normalization.</summary>
internal sealed class ConservativeSemanticRewriter(SemanticModel model, ExpressionOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitExpressionStatement(ExpressionStatementSyntax node)
    {
        if (options.PreferIfOverBooleanConditionalAssignment && Safe(node) && node.Parent is BlockSyntax &&
            node.Expression is AssignmentExpressionSyntax assignmentForIf && assignmentForIf.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
            assignmentForIf.Left is IdentifierNameSyntax target && assignmentForIf.Right is ConditionalExpressionSyntax conditional &&
            conditional.Condition is IdentifierNameSyntax condition && IsBooleanLiteral(conditional.WhenTrue) && IsBooleanLiteral(conditional.WhenFalse) &&
            IsUnaliasedBoolean(model.GetSymbolInfo(target).Symbol) && IsUnaliasedBoolean(model.GetSymbolInfo(condition).Symbol))
        {
            StatementSyntax yes = SyntaxFactory.ExpressionStatement(SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression, target.WithoutTrivia(), conditional.WhenTrue.WithoutTrivia()));
            StatementSyntax no = SyntaxFactory.ExpressionStatement(SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression, target.WithoutTrivia(), conditional.WhenFalse.WithoutTrivia()));
            return SyntaxFactory.IfStatement(condition.WithoutTrivia(), yes, SyntaxFactory.ElseClause(no)).WithTriviaFrom(node);
        }
        // A later local named `_` can also change how a newly inserted discard binds.
        // Conservatively skip the entire enclosing function when any such token exists.
        SyntaxNode scope = node.Ancestors().FirstOrDefault(n => n is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax)
            ?? node.SyntaxTree.GetRoot();
        if (!Safe(node) || model.LookupSymbols(node.SpanStart, name: "_").Length != 0 ||
            scope.DescendantTokens().Any(t => t.IsKind(SyntaxKind.IdentifierToken) && t.ValueText == "_"))
        {
            return base.VisitExpressionStatement(node);
        }

        InvocationExpressionSyntax? invocation = null;
        if (options.DiscardUnusedInvocationResults && node.Expression is InvocationExpressionSyntax call)
        {
            invocation = call;
        }
        else if (options.DiscardUnreadLocalAssignments && node.Expression is AssignmentExpressionSyntax assignment &&
            assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) && assignment.Left is IdentifierNameSyntax identifier &&
            assignment.Right is InvocationExpressionSyntax right && model.GetSymbolInfo(identifier).Symbol is ILocalSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Int32 } local &&
            model.GetTypeInfo(right).Type?.SpecialType == SpecialType.System_Int32 &&
            node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is MethodDeclarationSyntax method &&
            method.DescendantNodes().OfType<IdentifierNameSyntax>().Count(n => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n).Symbol, local)) == 1)
        {
            invocation = right;
        }

        if (invocation is null || model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { ReturnsVoid: false, ReturnsByRef: false, ReturnsByRefReadonly: false } symbol ||
            symbol.ReturnType.TypeKind is TypeKind.Error or TypeKind.Dynamic)
        {
            return base.VisitExpressionStatement(node);
        }

        return node.WithExpression(SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression,
            SyntaxFactory.IdentifierName("_"), invocation.WithoutTrivia())).WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitConditionalExpression(ConditionalExpressionSyntax node)
    {
        if (!options.PreferNullConditionalForStringLength || !Safe(node) || !InUncapturedMethod(node) ||
            node.Condition is not IsPatternExpressionSyntax { Expression: IdentifierNameSyntax test, Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } ||
            !node.WhenTrue.IsKind(SyntaxKind.NullLiteralExpression) ||
            node.WhenFalse is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver, Name.Identifier.ValueText: "Length" } access ||
            model.GetSymbolInfo(test).Symbol is not IParameterSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_String } parameter ||
            !SymbolEqualityComparer.Default.Equals(parameter, model.GetSymbolInfo(receiver).Symbol) ||
            model.GetSymbolInfo(access).Symbol is not IPropertySymbol { Name: "Length", ContainingType.SpecialType: SpecialType.System_String } ||
            model.GetTypeInfo(node).ConvertedType is not INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments.Length: 1 } nullable ||
            nullable.TypeArguments[0].SpecialType != SpecialType.System_Int32)
        {
            return base.VisitConditionalExpression(node);
        }

        return SyntaxFactory.ParseExpression($"{receiver.WithoutTrivia()}?.Length").WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitElementAccessExpression(ElementAccessExpressionSyntax node)
    {
        if (!options.PreferIndexForLastStringCharacter || !Safe(node) || !InUncapturedMethod(node) ||
            node.Expression is not IdentifierNameSyntax receiver || node.ArgumentList.Arguments.Count != 1 ||
            node.ArgumentList.Arguments[0].Expression is not BinaryExpressionSyntax subtract || !subtract.IsKind(SyntaxKind.SubtractExpression) ||
            subtract.Left is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax lengthReceiver, Name.Identifier.ValueText: "Length" } length ||
            subtract.Right is not LiteralExpressionSyntax number || model.GetConstantValue(number) is not { HasValue: true, Value: int value } || value != 1 ||
            model.GetSymbolInfo(receiver).Symbol is not IParameterSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_String } parameter ||
            !SymbolEqualityComparer.Default.Equals(parameter, model.GetSymbolInfo(lengthReceiver).Symbol) ||
            model.GetSymbolInfo(length).Symbol is not IPropertySymbol { Name: "Length", ContainingType.SpecialType: SpecialType.System_String })
        {
            return base.VisitElementAccessExpression(node);
        }

        return SyntaxFactory.ParseExpression($"{receiver.WithoutTrivia()}[^1]").WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node)
    {
        if (!options.PreferRangeForLiteralSubstring || !Safe(node) || node.Ancestors().Any(n => n is AnonymousFunctionExpressionSyntax) ||
            node.Expression is not MemberAccessExpressionSyntax { Expression: LiteralExpressionSyntax literal, Name.Identifier.ValueText: "Substring" } ||
            !literal.IsKind(SyntaxKind.StringLiteralExpression) || node.ArgumentList.Arguments.Count != 1 ||
            node.ArgumentList.Arguments[0].Expression is not LiteralExpressionSyntax number ||
            model.GetConstantValue(number) is not { HasValue: true, Value: int start } || start <= 0 || start > literal.Token.ValueText.Length ||
            model.GetSymbolInfo(node).Symbol is not IMethodSymbol { Name: "Substring", Parameters.Length: 1, ContainingType.SpecialType: SpecialType.System_String })
        {
            return base.VisitInvocationExpression(node);
        }

        return SyntaxFactory.ParseExpression($"{literal.WithoutTrivia()}[{number.WithoutTrivia()}..]").WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
    {
        if (!options.PreferExplicitTupleElementNames || !Safe(node) || node.Expression is not IdentifierNameSyntax ||
            node.Ancestors().Any(a => a is AnonymousFunctionExpressionSyntax or InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } }) ||
            !node.Name.Identifier.ValueText.StartsWith("Item", StringComparison.Ordinal) ||
            !int.TryParse(node.Name.Identifier.ValueText.AsSpan(4), out int ordinal) || ordinal < 1 ||
            model.GetTypeInfo(node.Expression).Type is not INamedTypeSymbol { IsTupleType: true } tuple || ordinal > tuple.TupleElements.Length ||
            model.GetSymbolInfo(node).Symbol is not IFieldSymbol field)
        {
            return base.VisitMemberAccessExpression(node);
        }

        IFieldSymbol element = tuple.TupleElements[ordinal - 1];
        if (!element.IsExplicitlyNamedTupleElement || element.Name == node.Name.Identifier.ValueText ||
            !SymbolEqualityComparer.Default.Equals(element.CorrespondingTupleField, field))
        {
            return base.VisitMemberAccessExpression(node);
        }

        string identifier = SyntaxFacts.GetKeywordKind(element.Name) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(element.Name) != SyntaxKind.None
            ? "@" + element.Name : element.Name;
        if (SyntaxFactory.ParseName(identifier) is not IdentifierNameSyntax name || name.ContainsDiagnostics)
        {
            return base.VisitMemberAccessExpression(node);
        }

        return node.WithName(name.WithTriviaFrom(node.Name));
    }

    private static bool IsBooleanLiteral(ExpressionSyntax node)
    {
        return node.IsKind(SyntaxKind.TrueLiteralExpression) || node.IsKind(SyntaxKind.FalseLiteralExpression);
    }

    private static bool IsUnaliasedBoolean(ISymbol? symbol)
    {
        return symbol switch
        {
            ILocalSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Boolean } => true,
            IParameterSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Boolean } => true,
            _ => false
        };
    }

    private static bool InUncapturedMethod(SyntaxNode node)
    {
        return node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { Body: { } body } &&
        !body.DescendantNodes().Any(n => n is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }

    private static bool Safe(SyntaxNode n)
    {
        return !n.ContainsDirectives && !n.DescendantTrivia().Any(t =>
            !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
