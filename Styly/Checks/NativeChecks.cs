using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Styly.Checks;

/// <summary>Conservative project-check findings; never changes source.</summary>
public static class NativeChecks
{
    public static IReadOnlyList<NativeFinding> Analyze(SyntaxNode root, SemanticModel model, CheckOptions options, string filePath, string configDirectory)
    {
        List<NativeFinding> findings = [];
        if (options.NamespaceMatchesFolder != CheckSeverity.Off)
            CheckNamespace(root, options, filePath, configDirectory, findings);
        foreach (SyntaxNode node in root.DescendantNodes())
        {
            if (options.PreferDeconstructedTuple != CheckSeverity.Off && node is VariableDeclaratorSyntax tupleVariable && IsDeconstructCandidate(tupleVariable, model))
                Add(findings, options.PreferDeconstructedTuple, tupleVariable.Identifier, "Consider deconstructing this tuple declaration.");

            if (options.PreferLocalFunction != CheckSeverity.Off && node is VariableDeclaratorSyntax anonymousVariable && IsLocalFunctionCandidate(anonymousVariable, model))
                Add(findings, options.PreferLocalFunction, anonymousVariable.Identifier, "Consider a local function instead of this anonymous function.");

            if (options.PreferUtf8StringLiteral != CheckSeverity.Off && node is InvocationExpressionSyntax utf8Call && IsUtf8Candidate(utf8Call, model))
                Add(findings, options.PreferUtf8StringLiteral, utf8Call.GetFirstToken(), "Consider a UTF-8 string literal; verify encoding and lifetime requirements.");

            if (options.PreferCollectionCountOverAny != CheckSeverity.Off && node is InvocationExpressionSyntax anyCall && IsAnyCandidate(anyCall, model))
                Add(findings, options.PreferCollectionCountOverAny, anyCall.GetFirstToken(), "Consider the collection Count property instead of Enumerable.Any().", CheckCategory.Performance);

            if (options.AvoidThrowingSystemException != CheckSeverity.Off && node is ThrowExpressionSyntax throwExpression && IsDirectSystemException(throwExpression.Expression, model))
                Add(findings, options.AvoidThrowingSystemException, throwExpression.ThrowKeyword, "Avoid throwing System.Exception directly; choose a specific exception.");

            if (options.AvoidThrowingSystemException != CheckSeverity.Off && node is ThrowStatementSyntax throwStatement && IsDirectSystemException(throwStatement.Expression, model))
                Add(findings, options.AvoidThrowingSystemException, throwStatement.ThrowKeyword, "Avoid throwing System.Exception directly; choose a specific exception.");

            if (options.PreferXunitSinglePredicate != CheckSeverity.Off && node is InvocationExpressionSyntax single && IsXunitSingleWhereCandidate(single, model))
                Add(findings, options.PreferXunitSinglePredicate, single.GetFirstToken(), "Consider the xUnit Assert.Single predicate overload instead of filtering with Enumerable.Where.");

            if (options.PreferXunitTestCancellationToken != CheckSeverity.Off && node is InvocationExpressionSyntax cancellationCall && IsXunitCancellationCandidate(cancellationCall, model))
                Add(findings, options.PreferXunitTestCancellationToken, cancellationCall.GetFirstToken(), "Consider passing the current xUnit test cancellation token to this invocation.");

            if (options.MissingEnumSwitchCases != CheckSeverity.Off && node is SwitchStatementSyntax switchStatement && HasMissingEnumSwitchCases(switchStatement, model))
                Add(findings, options.MissingEnumSwitchCases, switchStatement.SwitchKeyword, "Consider explicitly handling the missing enum switch cases.");

            if (options.RequireDefaultEnumSwitchCase != CheckSeverity.Off && node is SwitchStatementSyntax defaultSwitch && HasNoDefaultEnumSwitchCase(defaultSwitch, model))
                Add(findings, options.RequireDefaultEnumSwitchCase, defaultSwitch.SwitchKeyword, "Consider adding a default case to this enum switch.");

            if (options.MissingEnumSwitchExpressionArms != CheckSeverity.Off && node is SwitchExpressionSyntax switchExpression && HasMissingEnumSwitchArms(switchExpression, model))
                Add(findings, options.MissingEnumSwitchExpressionArms, switchExpression.SwitchKeyword, "Consider explicitly handling the missing enum switch expression arms.");

            if (options.AvoidPrimaryConstructors != CheckSeverity.Off && node is TypeDeclarationSyntax type &&
                type is ClassDeclarationSyntax or StructDeclarationSyntax && type.ParameterList is not null)
                Add(findings, options.AvoidPrimaryConstructors, type.Identifier, "Avoid primary constructors.");

            if (options.PreferTopLevelEntryPoint != CheckSeverity.Off && node is MethodDeclarationSyntax entry && IsSimpleEntryPoint(entry, root))
                Add(findings, options.PreferTopLevelEntryPoint, entry.Identifier, "Consider a top-level entry point.");

            if (options.PreferDedicatedLock != CheckSeverity.Off && node is LockStatementSyntax lockStatement && IsPrivateObjectLock(lockStatement, root, model))
                Add(findings, options.PreferDedicatedLock, lockStatement.LockKeyword, "Consider a dedicated System.Threading.Lock; review all synchronization uses first.");

            if (options.IgnoredInvocationResult != CheckSeverity.Off && node is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax call } &&
                model.GetSymbolInfo(call).Symbol is IMethodSymbol { ReturnsVoid: false } method && method.ReturnType.TypeKind is not (TypeKind.Error or TypeKind.Dynamic))
                Add(findings, options.IgnoredInvocationResult, call.GetFirstToken(), "Invocation result is ignored.");

            if (options.PreferCollectionExpression != CheckSeverity.Off && node is ArrayCreationExpressionSyntax array && IsSimpleArrayInitializer(array, model))
                Add(findings, options.PreferCollectionExpression, array.NewKeyword, "Consider a collection expression for this array initializer.");

            if (options.PreferCollectionExpressionForArrayToList != CheckSeverity.Off && node is InvocationExpressionSyntax toList && IsArrayToListCandidate(toList, model))
                Add(findings, options.PreferCollectionExpressionForArrayToList, toList.GetFirstToken(), "Consider a collection expression instead of this array ToList chain; review allocation semantics.");

            if (options.PreferCollectionExpressionForEnumerableToArrayReturn != CheckSeverity.Off && node is InvocationExpressionSyntax toArray && IsEnumerableToArrayReturnCandidate(toArray, model))
                Add(findings, options.PreferCollectionExpressionForEnumerableToArrayReturn, ((MemberAccessExpressionSyntax)toArray.Expression).Name.Identifier, "Consider a collection expression for this Enumerable.ToArray return; review enumeration, allocation and runtime type semantics.");

            if (options.PreferAutoProperty != CheckSeverity.Off && node is PropertyDeclarationSyntax property && IsSimpleAutoPropertyCandidate(property, root, model))
                Add(findings, options.PreferAutoProperty, property.Identifier, "Consider an auto-property; review field and serialization semantics first.");

            if (options.PreferConditionalDelegateInvocation != CheckSeverity.Off && node is IfStatementSyntax ifStatement && IsSimpleDelegateCheck(ifStatement, model))
                Add(findings, options.PreferConditionalDelegateInvocation, ifStatement.IfKeyword, "Consider conditional delegate invocation.");

            if (options.UnusedPrivateStaticParameter != CheckSeverity.Off && node is MethodDeclarationSyntax methodDeclaration)
                CheckUnusedParameters(methodDeclaration, model, options.UnusedPrivateStaticParameter, findings);
        }
        return findings.Select(f => f with { Severity = options.Categories.Apply(f.Severity, f.Category) })
            .Where(f => f.Severity != CheckSeverity.Off).ToArray();
    }

    private static bool IsDirectSystemException(ExpressionSyntax? expression, SemanticModel model)
    {
        if (expression is not (ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax))
            return false;
        return SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(expression).Type,
            model.Compilation.GetTypeByMetadataName("System.Exception"));
    }

    private static bool HasNoDefaultEnumSwitchCase(SwitchStatementSyntax node, SemanticModel model)
    {
        if (model.GetTypeInfo(node.Expression).Type is not INamedTypeSymbol { TypeKind: TypeKind.Enum } type ||
            type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "System.FlagsAttribute"))
            return false;
        var labels = node.Sections.SelectMany(section => section.Labels).ToArray();
        return labels.All(label => label is CaseSwitchLabelSyntax);
    }

    private static bool HasMissingEnumSwitchCases(SwitchStatementSyntax node, SemanticModel model)
    {
        // Pattern labels, guards, and non-enum inputs require broader analysis.
        var labels = node.Sections.SelectMany(section => section.Labels).ToArray();
        if (labels.Any(label => label is not (CaseSwitchLabelSyntax or DefaultSwitchLabelSyntax)))
            return false;
        return HasMissingEnumValues(node.Expression, labels.OfType<CaseSwitchLabelSyntax>().Select(label => label.Value), model);
    }

    private static bool HasMissingEnumSwitchArms(SwitchExpressionSyntax node, SemanticModel model)
    {
        if (node.Arms.Any(arm => arm.WhenClause is not null || arm.Pattern is not (ConstantPatternSyntax or DiscardPatternSyntax)))
            return false;
        return HasMissingEnumValues(node.GoverningExpression,
            node.Arms.Select(arm => arm.Pattern).OfType<ConstantPatternSyntax>().Select(pattern => pattern.Expression), model);
    }

    private static bool HasMissingEnumValues(ExpressionSyntax expression, IEnumerable<ExpressionSyntax> covered, SemanticModel model)
    {
        if (model.GetTypeInfo(expression).Type is not INamedTypeSymbol { TypeKind: TypeKind.Enum } type ||
            type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "System.FlagsAttribute"))
            return false;
        var values = type.GetMembers().OfType<IFieldSymbol>().Where(field => field.HasConstantValue)
            .Select(field => field.ConstantValue).Where(value => value is not null).ToHashSet();
        if (values.Count == 0) return false;
        foreach (ExpressionSyntax caseExpression in covered)
        {
            Optional<object?> value = model.GetConstantValue(caseExpression);
            if (!value.HasValue || value.Value is null) return false;
            values.Remove(value.Value);
        }
        return values.Count > 0;
    }

    private static bool IsXunitCancellationCandidate(InvocationExpressionSyntax node, SemanticModel model)
    {
        // Limit the check to direct calls in a bound xUnit test method. Calls in
        // nested lambdas/local functions may execute outside the test lifetime.
        MethodDeclarationSyntax? test = null;
        foreach (SyntaxNode ancestor in node.Ancestors())
        {
            if (ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
                return false;
            if (ancestor is MethodDeclarationSyntax method)
            {
                test = method;
                break;
            }
        }
        if (test is null || model.GetDeclaredSymbol(test) is not IMethodSymbol methodSymbol ||
            !methodSymbol.GetAttributes().Any(attribute => attribute.AttributeClass is { } type &&
                type.ToDisplayString() is "Xunit.FactAttribute" or "Xunit.TheoryAttribute" &&
                type.ContainingAssembly.Name.StartsWith("xunit.", StringComparison.OrdinalIgnoreCase)) ||
            model.GetOperation(node) is not IInvocationOperation operation)
            return false;

        // Only flag an omitted optional CancellationToken on the bound overload;
        // do not guess at overloads or overwrite an explicitly supplied token.
        return operation.Arguments.Any(argument => argument.ArgumentKind == ArgumentKind.DefaultValue &&
            argument.Parameter is { IsOptional: true } parameter &&
            parameter.Type.ToDisplayString() == "System.Threading.CancellationToken");
    }

    private static bool IsXunitSingleWhereCandidate(InvocationExpressionSyntax node, SemanticModel model)
    {
        if (node.ArgumentList.Arguments.Count != 1 ||
            node.ArgumentList.Arguments[0].Expression is not InvocationExpressionSyntax where ||
            where.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Where" } ||
            where.ArgumentList.Arguments.Count != 1 ||
            where.ArgumentList.Arguments[0].Expression is not LambdaExpressionSyntax predicate ||
            model.GetSymbolInfo(node).Symbol is not IMethodSymbol { Name: "Single", IsStatic: true } single ||
            single.ContainingType.ToDisplayString() != "Xunit.Assert" ||
            !single.ContainingAssembly.Name.StartsWith("xunit.", StringComparison.OrdinalIgnoreCase) ||
            model.GetSymbolInfo(where).Symbol is not IMethodSymbol { ReducedFrom: { } original } ||
            original.Name != "Where" || original.ContainingType.ToDisplayString() != "System.Linq.Enumerable" ||
            model.GetTypeInfo(predicate).ConvertedType is not INamedTypeSymbol { DelegateInvokeMethod: { } invoke } ||
            invoke.Parameters.Length != 1 || invoke.ReturnType.SpecialType != SpecialType.System_Boolean)
            return false;
        // Advisory only: overload resolution and evaluation semantics must be
        // reviewed by the caller. Indexed predicates are intentionally excluded.
        return true;
    }

    private static bool IsDeconstructCandidate(VariableDeclaratorSyntax variable, SemanticModel model)
    {
        if (variable.Parent is not VariableDeclarationSyntax { Variables.Count: 1, Parent: LocalDeclarationStatementSyntax } ||
            variable.Initializer?.Value is not (TupleExpressionSyntax { Arguments.Count: 2 } or AwaitExpressionSyntax { Expression: InvocationExpressionSyntax }) ||
            model.GetDeclaredSymbol(variable) is not ILocalSymbol { Type: INamedTypeSymbol { IsTupleType: true } } local ||
            variable.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not MethodDeclarationSyntax method) return false;
        var uses = method.DescendantNodes().OfType<IdentifierNameSyntax>()
            .Where(n => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n).Symbol, local)).ToArray();
        return uses.Length > 0 && uses.All(n => n.Parent is MemberAccessExpressionSyntax access && access.Expression == n &&
            model.GetSymbolInfo(access).Symbol is IFieldSymbol { CorrespondingTupleField: not null } &&
            access.Parent is not AssignmentExpressionSyntax &&
            (access.Parent is not ArgumentSyntax argument || argument.RefKindKeyword.IsKind(SyntaxKind.None)) &&
            !access.Ancestors().Any(a => a is InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } }));
    }

    private static bool IsLocalFunctionCandidate(VariableDeclaratorSyntax variable, SemanticModel model)
    {
        if (variable.Parent is not VariableDeclarationSyntax { Variables.Count: 1, Parent: LocalDeclarationStatementSyntax } declaration || declaration.Type.IsVar ||
            variable.Initializer?.Value is not AnonymousMethodExpressionSyntax { ParameterList: null, Block.Statements.Count: 1 } anonymous ||
            anonymous.Block.Statements[0] is not ReturnStatementSyntax { Expression: LiteralExpressionSyntax literal } ||
            model.GetConstantValue(literal) is not { HasValue: true, Value: int } ||
            model.GetDeclaredSymbol(variable) is not ILocalSymbol { Type: INamedTypeSymbol { TypeKind: TypeKind.Delegate, DelegateInvokeMethod: { Parameters.Length: 0, ReturnType.SpecialType: SpecialType.System_Int32 } } } local ||
            variable.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not MethodDeclarationSyntax method) return false;
        var uses = method.DescendantNodes().OfType<IdentifierNameSyntax>().Where(n => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n).Symbol, local)).ToArray();
        return uses.Length > 0 && uses.All(n => n.Parent is InvocationExpressionSyntax invocation && invocation.Expression == n);
    }

    private static bool IsUtf8Candidate(InvocationExpressionSyntax node, SemanticModel model)
    {
        if (node.ArgumentList.Arguments.Count != 1 || node.ArgumentList.Arguments[0].Expression is not LiteralExpressionSyntax literal ||
            !literal.IsKind(SyntaxKind.StringLiteralExpression) || node.Expression is not MemberAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax encoding } ||
            model.GetSymbolInfo(encoding).Symbol is not IPropertySymbol { Name: "UTF8", IsStatic: true } property ||
            property.ContainingType.ToDisplayString() != "System.Text.Encoding" ||
            model.GetSymbolInfo(node).Symbol is not IMethodSymbol { Name: "GetBytes", Parameters.Length: 1 } method ||
            method.ContainingType.ToDisplayString() != "System.Text.Encoding" || method.Parameters[0].Type.SpecialType != SpecialType.System_String ||
            node.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } || declaration.Type.IsVar ||
            model.GetTypeInfo(node).ConvertedType is not INamedTypeSymbol { MetadataName: "ReadOnlySpan`1", TypeArguments.Length: 1 } target ||
            target.ContainingNamespace.ToDisplayString() != "System" || target.TypeArguments[0].SpecialType != SpecialType.System_Byte) return false;
        // Invalid surrogate sequences are not valid UTF-8 string literals.
        string text = literal.Token.ValueText;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i])) { if (++i >= text.Length || !char.IsLowSurrogate(text[i])) return false; }
            else if (char.IsLowSurrogate(text[i])) return false;
        }
        return true;
    }

    private static bool IsAnyCandidate(InvocationExpressionSyntax node, SemanticModel model) =>
        node.Expression is MemberAccessExpressionSyntax member && member.Name.Identifier.ValueText == "Any" && node.ArgumentList.Arguments.Count == 0 &&
        model.GetSymbolInfo(node).Symbol is IMethodSymbol { ReducedFrom: { } original } && original.ContainingType.ToDisplayString() == "System.Linq.Enumerable" &&
        model.GetTypeInfo(member.Expression).Type is INamedTypeSymbol { MetadataName: "List`1" } list && list.ContainingNamespace.ToDisplayString() == "System.Collections.Generic";

    private static bool IsSimpleEntryPoint(MethodDeclarationSyntax method, SyntaxNode root) =>
        method.Identifier.ValueText == "Main" && method.ParameterList.Parameters.Count == 0 && method.Body is not null &&
        method.ReturnType is PredefinedTypeSyntax type && type.Keyword.IsKind(SyntaxKind.VoidKeyword) &&
        method.Modifiers.Any(SyntaxKind.StaticKeyword) && !method.Modifiers.Any(SyntaxKind.AsyncKeyword) && method.AttributeLists.Count == 0 &&
        method.Parent is ClassDeclarationSyntax { Identifier.ValueText: "Program", Members.Count: 1, Parent: CompilationUnitSyntax unit } &&
        unit == root && unit.Members.Count == 1;

    private static bool IsPrivateObjectLock(LockStatementSyntax node, SyntaxNode root, SemanticModel model)
    {
        if (model.GetSymbolInfo(node.Expression).Symbol is not IFieldSymbol { IsReadOnly: true, DeclaredAccessibility: Accessibility.Private, Type.SpecialType: SpecialType.System_Object } field)
            return false;
        // Do not suggest a replacement if the field is also used for a non-lock operation in this file.
        return root.DescendantNodes().OfType<IdentifierNameSyntax>()
            .Where(n => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n).Symbol, field))
            .All(n => n.Parent is LockStatementSyntax lockNode && lockNode.Expression == n);
    }

    private static bool IsSimpleArrayInitializer(ArrayCreationExpressionSyntax node, SemanticModel model) =>
        node.SyntaxTree.Options is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp12 } &&
        node.Initializer is not null && node.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } &&
        !declaration.Type.IsVar && model.GetTypeInfo(node).Type is IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Int32 } &&
        model.GetTypeInfo(node).ConvertedType is IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Int32 } &&
        node.Initializer.Expressions.All(e => model.GetConstantValue(e) is { HasValue: true, Value: int });

    private static bool IsArrayToListCandidate(InvocationExpressionSyntax node, SemanticModel model)
    {
        if (node.SyntaxTree.Options is not CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp12 } ||
            node.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } ||
            declaration.Type.IsVar || node.ArgumentList.Arguments.Count != 0 ||
            node.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToList" } member ||
            member.Expression is not (ImplicitArrayCreationExpressionSyntax or ArrayCreationExpressionSyntax) ||
            model.GetSymbolInfo(node).Symbol is not IMethodSymbol { ReducedFrom: { } original } ||
            original.ContainingType.ToDisplayString() != "System.Linq.Enumerable" || original.Name != "ToList" ||
            model.GetTypeInfo(member.Expression).Type is not IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Int32 } ||
            model.GetTypeInfo(node).Type is not INamedTypeSymbol { MetadataName: "List`1", TypeArguments.Length: 1 } result ||
            result.ContainingNamespace.ToDisplayString() != "System.Collections.Generic" || result.TypeArguments[0].SpecialType != SpecialType.System_Int32)
            return false;
        return SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(declaration.Type).Type, result);
    }

    private static bool IsEnumerableToArrayReturnCandidate(InvocationExpressionSyntax node, SemanticModel model)
    {
        if (node.SyntaxTree.Options is not CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp12 } ||
            node.Parent is not ReturnStatementSyntax || node.ArgumentList.Arguments.Count != 0 ||
            node.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToArray" } ||
            model.GetSymbolInfo(node).Symbol is not IMethodSymbol { ReducedFrom: { } original } ||
            original.ContainingType.ToDisplayString() != "System.Linq.Enumerable" || original.Name != "ToArray" ||
            model.GetTypeInfo(node).Type is not IArrayTypeSymbol { Rank: 1 } result)
            return false;
        // The narrowly supported context is a direct return converted to
        // IReadOnlyList<T>; other targets and implicit conversions are not checked.
        return model.GetTypeInfo(node).ConvertedType is INamedTypeSymbol { MetadataName: "IReadOnlyList`1", TypeArguments.Length: 1 } target &&
            target.ContainingNamespace.ToDisplayString() == "System.Collections.Generic" &&
            SymbolEqualityComparer.Default.Equals(result.ElementType, target.TypeArguments[0]);
    }

    private static bool IsSimpleDelegateCheck(IfStatementSyntax node, SemanticModel model)
    {
        if (node.Else is not null || node.Condition is not IsPatternExpressionSyntax
            { Expression: IdentifierNameSyntax check, Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } } ||
            node.Statement is not ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { Expression: IdentifierNameSyntax invoke, ArgumentList.Arguments.Count: 0 } } ||
            model.GetSymbolInfo(check).Symbol is not IParameterSymbol { RefKind: RefKind.None, Type.TypeKind: TypeKind.Delegate } parameter ||
            !SymbolEqualityComparer.Default.Equals(parameter, model.GetSymbolInfo(invoke).Symbol) ||
            node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { Body: { } body } ||
            body.DescendantNodes().Any(n => n is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)) return false;
        return true;
    }

    private static void CheckUnusedParameters(MethodDeclarationSyntax node, SemanticModel model, CheckSeverity severity, List<NativeFinding> findings)
    {
        if (!node.Modifiers.Any(SyntaxKind.PrivateKeyword) || !node.Modifiers.Any(SyntaxKind.StaticKeyword) ||
            node.Modifiers.Any(SyntaxKind.PartialKeyword) || node.AttributeLists.Count != 0 || node.Body is null && node.ExpressionBody is null) return;
        foreach (ParameterSyntax parameter in node.ParameterList.Parameters)
        {
            if (parameter.Identifier.ValueText == "_" || parameter.AttributeLists.Count != 0 ||
                model.GetDeclaredSymbol(parameter) is not IParameterSymbol { RefKind: RefKind.None } symbol) continue;
            if (node.DescendantNodes().OfType<IdentifierNameSyntax>().Any(n => SymbolEqualityComparer.Default.Equals(symbol, model.GetSymbolInfo(n).Symbol))) continue;
            Add(findings, severity, parameter.Identifier, "Private static method parameter is unused.");
        }
    }

    private static bool IsSimpleAutoPropertyCandidate(PropertyDeclarationSyntax node, SyntaxNode root, SemanticModel model)
    {
        if (node.AttributeLists.Count != 0 || node.Initializer is not null || node.ExplicitInterfaceSpecifier is not null ||
            node.Parent is not ClassDeclarationSyntax owner || owner.Modifiers.Any(SyntaxKind.PartialKeyword) ||
            node.AccessorList is not { Accessors.Count: 2 } list) return false;
        AccessorDeclarationSyntax? getter = list.Accessors.FirstOrDefault(a => a.IsKind(SyntaxKind.GetAccessorDeclaration));
        AccessorDeclarationSyntax? setter = list.Accessors.FirstOrDefault(a => a.IsKind(SyntaxKind.SetAccessorDeclaration));
        if (getter is not { AttributeLists.Count: 0, Body.Statements.Count: 1 } || setter is not { AttributeLists.Count: 0, Body.Statements.Count: 1 } ||
            getter.Body.Statements[0] is not ReturnStatementSyntax { Expression: IdentifierNameSyntax read } ||
            setter.Body.Statements[0] is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax
                { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: IdentifierNameSyntax write, Right: IdentifierNameSyntax value } } ||
            value.Identifier.ValueText != "value" || model.GetSymbolInfo(read).Symbol is not IFieldSymbol { IsReadOnly: false, IsStatic: false, IsVolatile: false, DeclaredAccessibility: Accessibility.Private } field ||
            !SymbolEqualityComparer.Default.Equals(field, model.GetSymbolInfo(write).Symbol) ||
            !SymbolEqualityComparer.Default.Equals(field.ContainingType, model.GetDeclaredSymbol(owner)) ||
            field.DeclaringSyntaxReferences.Length != 1 || field.DeclaringSyntaxReferences[0].GetSyntax() is not VariableDeclaratorSyntax { Initializer: null, Parent.Parent: FieldDeclarationSyntax declaration } ||
            declaration.AttributeLists.Count != 0 || declaration.Declaration.Variables.Count != 1)
            return false;
        return root.DescendantNodes().OfType<IdentifierNameSyntax>()
            .Count(n => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n).Symbol, field)) == 2;
    }

    private static void CheckNamespace(SyntaxNode root, CheckOptions options, string filePath, string configDirectory, List<NativeFinding> findings)
    {
        string prefix = options.NamespaceFolderRoot?.Trim() ?? "";
        string[] prefixParts = prefix.Split('.');
        if (prefixParts.Length == 0 || prefixParts.Any(p => !SyntaxFacts.IsValidIdentifier(p)))
            throw new InvalidDataException("checks.namespace_folder_root must be a nonempty dot-separated C# namespace when the namespace-folder check is enabled.");
        string relative = Path.GetRelativePath(configDirectory, filePath);
        string? directory = Path.GetDirectoryName(relative);
        string[] parts = string.IsNullOrEmpty(directory) ? [] : directory.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (Path.IsPathRooted(relative) || parts.Any(p => p == ".." || !SyntaxFacts.IsValidIdentifier(p))) return;
        if (root is not CompilationUnitSyntax unit || unit.Members.Count != 1 || unit.Members[0] is not BaseNamespaceDeclarationSyntax ns) return;
        string expected = string.Join('.', prefixParts.Concat(parts));
        if (!string.Equals(ns.Name.ToString(), expected, StringComparison.Ordinal))
            Add(findings, options.NamespaceMatchesFolder, ns.Name.GetFirstToken(), $"Namespace should match folder: '{expected}'.");
    }

    private static void Add(List<NativeFinding> findings, CheckSeverity severity, SyntaxToken token, string message, CheckCategory category = CheckCategory.Style)
    {
        var position = token.GetLocation().GetLineSpan().StartLinePosition;
        findings.Add(new(severity, message, position.Line + 1, position.Character + 1, category));
    }
}
