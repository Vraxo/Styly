using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Naming;

public sealed record NamingFinding(string Name, string Message, int Line, int Column, NamingSeverity Severity = NamingSeverity.Suggestion);

/// <summary>Conservative naming checks; never renames declarations.</summary>
public static class NamingChecks
{
    public static IReadOnlyList<NamingFinding> Analyze(SyntaxNode root, NamingOptions options)
    {
        return Analyze(root, options, semanticModel: null);
    }

    /// <summary>
    /// Analyzes naming rules, using semantic attribute identity for test methods
    /// when a semantic model is available and syntax-based fallback otherwise.
    /// </summary>
    public static IReadOnlyList<NamingFinding> Analyze(SyntaxNode root, NamingOptions options, SemanticModel? semanticModel)
    {
        if (options.CheckInterfacePrefix && string.IsNullOrEmpty(options.InterfacePrefix))
        {
            throw new InvalidDataException("naming.interface_prefix must not be empty when the interface check is enabled.");
        }

        TestMethodNamingChecks.Validate(options);

        List<NamingFinding> findings = [];
        foreach (SyntaxNode node in root.DescendantNodes())
        {
            if (node is BaseTypeDeclarationSyntax type)
            {
                if (type is InterfaceDeclarationSyntax && options.CheckInterfacePrefix &&
                    !type.Identifier.ValueText.StartsWith(options.InterfacePrefix, StringComparison.Ordinal))
                {
                    Add(type.Identifier, $"Interface names must start with '{options.InterfacePrefix}'.", findings);
                }

                if (options.CheckTypesPascalCase && !IsPascalCase(type.Identifier.ValueText))
                {
                    Add(type.Identifier, "Type name must use PascalCase.", findings);
                }
            }

            if (!options.CheckMembersPascalCase)
            {
                continue;
            }

            switch (node)
            {
                case MethodDeclarationSyntax method:
                    if (!TestMethodNamingChecks.OwnsMethod(method, options, semanticModel))
                    {
                        CheckMember(method.Identifier, findings);
                    }

                    break;
                case PropertyDeclarationSyntax property:
                    CheckMember(property.Identifier, findings);
                    break;
                case EventDeclarationSyntax @event:
                    CheckMember(@event.Identifier, findings);
                    break;
                case EventFieldDeclarationSyntax eventField:
                    foreach (VariableDeclaratorSyntax variable in eventField.Declaration.Variables)
                    {
                        CheckMember(variable.Identifier, findings);
                    }

                    break;
                default:
                    break;
            }
        }
        ConfigurableNamingChecks.Analyze(root, options, findings, semanticModel);
        TestMethodNamingChecks.Analyze(root, options, findings, semanticModel);
        return findings;
    }

    // This is Styly's simple convention, not a claim to reproduce every Roslyn naming heuristic.
    internal static bool IsPascalCase(string name)
    {
        return name.Length > 0 && char.IsUpper(name[0]) && !name.Contains('_');
    }

    private static void CheckMember(SyntaxToken token, List<NamingFinding> findings)
    {
        if (!IsPascalCase(token.ValueText))
        {
            Add(token, "Member name must use PascalCase.", findings);
        }
    }

    private static void Add(SyntaxToken token, string message, List<NamingFinding> findings)
    {
        var position = token.GetLocation().GetLineSpan().StartLinePosition;
        findings.Add(new(token.ValueText, message, position.Line + 1, position.Character + 1));
    }
}
