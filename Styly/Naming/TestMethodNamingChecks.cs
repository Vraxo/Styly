using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Naming;

/// <summary>Reports xUnit test method names that do not follow the configured convention.</summary>
internal static class TestMethodNamingChecks
{
    private const string ExpectedFormats = "[UnitOfWork]_[ExpectedResult] or [UnitOfWork]_[Scenario]_[ExpectedResult]";

    public static void Validate(NamingOptions options)
    {
        TestMethodNamingOptions rule = options.TestMethods;
        if (rule.Severity == NamingSeverity.Off)
        {
            return;
        }

        if (!Enum.IsDefined(rule.Severity) || !Enum.IsDefined(rule.Style))
        {
            throw new InvalidDataException("Invalid test method naming rule severity or style.");
        }
    }

    public static void Analyze(SyntaxNode root, NamingOptions options, List<NamingFinding> findings, SemanticModel? semanticModel)
    {
        TestMethodNamingOptions rule = options.TestMethods;
        if (rule.Severity == NamingSeverity.Off)
        {
            return;
        }

        foreach (MethodDeclarationSyntax method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            if (!IsTestMethod(method, semanticModel) || MatchesStyle(method.Identifier.ValueText, rule.Style))
            {
                continue;
            }

            var position = method.Identifier.GetLocation().GetLineSpan().StartLinePosition;
            findings.Add(new(
                method.Identifier.ValueText,
                $"Test method name must match {ExpectedFormats} with two or three nonempty PascalCase segments.",
                position.Line + 1,
                position.Character + 1,
                rule.Severity));
        }
    }

    /// <summary>
    /// Gets whether the dedicated test-method rule owns this method. Generic member
    /// rules yield to it so a valid underscore-separated test name is not rejected
    /// by a generic PascalCase rule at the same time.
    /// </summary>
    public static bool OwnsMethod(MethodDeclarationSyntax method, NamingOptions options, SemanticModel? semanticModel)
    {
        return options.TestMethods.Severity != NamingSeverity.Off && IsTestMethod(method, semanticModel);
    }

    private static bool MatchesStyle(string name, TestMethodNamingStyle style)
    {
        if (style != TestMethodNamingStyle.UnitOfWorkScenarioExpectedResult)
        {
            return false;
        }

        string[] segments = name.Split('_');
        return (segments.Length == 2 || segments.Length == 3) && segments.All(NamingChecks.IsPascalCase);
    }

    private static bool IsTestMethod(MethodDeclarationSyntax method, SemanticModel? semanticModel)
    {
        foreach (AttributeSyntax attribute in method.AttributeLists.SelectMany(static list => list.Attributes))
        {
            if (semanticModel is not null)
            {
                ISymbol? symbol = semanticModel.GetSymbolInfo(attribute).Symbol;
                if (symbol is not null)
                {
                    // GetSymbolInfo normally returns the attribute constructor,
                    // but accept a named type as well for custom semantic models.
                    INamedTypeSymbol? attributeType = symbol is INamedTypeSymbol namedType
                        ? namedType
                        : symbol.ContainingType;
                    // A resolved non-xUnit attribute must not fall back to its
                    // spelling: another namespace can also define FactAttribute.
                    if (attributeType is not null)
                    {
                        if (IsXunitTestAttribute(attributeType))
                        {
                            return true;
                        }

                        if (attributeType.TypeKind != TypeKind.Error)
                        {
                            continue;
                        }
                    }
                }
            }

            // The project formatter does not load the target project's package
            // references. This fallback keeps the common [Fact], [Theory], and
            // qualified forms useful in that syntax-only context.
            if (HasTestAttributeName(attribute.Name))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsXunitTestAttribute(INamedTypeSymbol attributeType)
    {
        for (INamedTypeSymbol? current = attributeType; current is not null; current = current.BaseType)
        {
            if (current.Name is "FactAttribute" or "TheoryAttribute" &&
                current.ContainingNamespace?.ToDisplayString() == "Xunit")
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasTestAttributeName(NameSyntax name)
    {
        string identifier = name switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => string.Empty
        };

        return identifier is "Fact" or "FactAttribute" or "Theory" or "TheoryAttribute";
    }
}
