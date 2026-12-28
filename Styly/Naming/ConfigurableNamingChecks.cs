using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Naming;

/// <summary>Syntax-only naming scopes and styles. Never renames declarations.</summary>
internal static class ConfigurableNamingChecks
{
    public static void Analyze(SyntaxNode root, NamingOptions options, List<NamingFinding> findings, SemanticModel? semanticModel = null)
    {
        foreach (NativeNamingRule rule in new[] { options.Interfaces, options.Types, options.Members })
        {
            if (rule.Severity == NamingSeverity.Off)
            {
                continue;
            }

            if (!Enum.IsDefined(rule.Severity) || !Enum.IsDefined(rule.Capitalization) ||
                rule.RequiredPrefix is null || rule.RequiredSuffix is null || rule.WordSeparator is null || rule.RequiredModifiers is null ||
                rule.RequiredModifiers.Any(s => string.IsNullOrWhiteSpace(s) || SyntaxFacts.GetKeywordKind(s) == SyntaxKind.None))
            {
                throw new InvalidDataException("Invalid naming rule severity, style, or required modifier.");
            }

            foreach (SyntaxNode node in root.DescendantNodes())
            {
                if (ReferenceEquals(rule, options.Members) && node is MethodDeclarationSyntax method &&
                    TestMethodNamingChecks.OwnsMethod(method, options, semanticModel))
                {
                    continue;
                }

                if (!TryDeclaration(node, rule, out SyntaxTokenList modifiers, out IEnumerable<SyntaxToken> names))
                {
                    continue;
                }

                if (!MatchesAccessibility(node, modifiers, rule) ||
                    rule.RequiredModifiers.Any(m => !modifiers.Any(t => t.ValueText == m)))
                {
                    continue;
                }

                foreach (SyntaxToken token in names)
                {
                    if (MatchesName(token.ValueText, rule))
                    {
                        continue;
                    }

                    var position = token.GetLocation().GetLineSpan().StartLinePosition;
                    findings.Add(new(token.ValueText, "Name does not match the configured naming style.", position.Line + 1, position.Character + 1, rule.Severity));
                }
            }
        }
    }

    private static bool TryDeclaration(SyntaxNode node, NativeNamingRule r, out SyntaxTokenList modifiers, out IEnumerable<SyntaxToken> names)
    {
        modifiers = default;
        names = [];
        SyntaxToken name = default;
        switch (node)
        {
            case RecordDeclarationSyntax d when d.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword) ? r.IncludeStructs : r.IncludeClasses:
                modifiers = d.Modifiers; name = d.Identifier; break;
            case ClassDeclarationSyntax d when r.IncludeClasses: modifiers = d.Modifiers; name = d.Identifier; break;
            case StructDeclarationSyntax d when r.IncludeStructs: modifiers = d.Modifiers; name = d.Identifier; break;
            case InterfaceDeclarationSyntax d when r.IncludeInterfaces: modifiers = d.Modifiers; name = d.Identifier; break;
            case EnumDeclarationSyntax d when r.IncludeEnums: modifiers = d.Modifiers; name = d.Identifier; break;
            case MethodDeclarationSyntax d when r.IncludeMethods && d.ExplicitInterfaceSpecifier is null: modifiers = d.Modifiers; name = d.Identifier; break;
            case PropertyDeclarationSyntax d when r.IncludeProperties && d.ExplicitInterfaceSpecifier is null: modifiers = d.Modifiers; name = d.Identifier; break;
            case EventDeclarationSyntax d when r.IncludeEvents && d.ExplicitInterfaceSpecifier is null: modifiers = d.Modifiers; name = d.Identifier; break;
            case EventFieldDeclarationSyntax d when r.IncludeEvents:
                modifiers = d.Modifiers; names = d.Declaration.Variables.Select(v => v.Identifier); return true;
            default: return false;
        }
        names = [name];
        return true;
    }

    private static bool MatchesAccessibility(SyntaxNode node, SyntaxTokenList modifiers, NativeNamingRule rule)
    {
        bool pub = modifiers.Any(SyntaxKind.PublicKeyword);
        bool priv = modifiers.Any(SyntaxKind.PrivateKeyword);
        bool prot = modifiers.Any(SyntaxKind.ProtectedKeyword);
        bool inner = modifiers.Any(SyntaxKind.InternalKeyword);
        if (priv && prot)
        {
            return rule.IncludePrivateProtected;
        }

        if (prot && inner)
        {
            return rule.IncludeProtectedInternal;
        }

        if (pub)
        {
            return rule.IncludePublic;
        }

        if (priv)
        {
            return rule.IncludePrivate;
        }

        if (prot)
        {
            return rule.IncludeProtected;
        }

        if (inner)
        {
            return rule.IncludeInternal;
        }

        if (node.Parent is InterfaceDeclarationSyntax)
        {
            return rule.IncludePublic;
        }

        return node.Parent is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax ? rule.IncludeInternal : rule.IncludePrivate;
    }

    private static bool MatchesName(string name, NativeNamingRule r)
    {
        if (!name.StartsWith(r.RequiredPrefix, StringComparison.Ordinal) || !name.EndsWith(r.RequiredSuffix, StringComparison.Ordinal) ||
            name.Length <= r.RequiredPrefix.Length + r.RequiredSuffix.Length)
        {
            return false;
        }

        string body = name.Substring(r.RequiredPrefix.Length, name.Length - r.RequiredPrefix.Length - r.RequiredSuffix.Length);
        if (r.WordSeparator.Length == 0 && body.Contains('_'))
        {
            return false;
        }

        string[] parts = r.WordSeparator.Length == 0 ? [body] : body.Split(r.WordSeparator, StringSplitOptions.None);
        if (parts.Any(string.IsNullOrEmpty))
        {
            return false;
        }

        return r.Capitalization switch
        {
            NamingCapitalization.PascalCase => parts.All(p => char.IsUpper(p[0])),
            NamingCapitalization.CamelCase => char.IsLower(parts[0][0]) && parts.Skip(1).All(p => char.IsUpper(p[0])),
            NamingCapitalization.UpperCase => parts.All(p => p.Equals(p, StringComparison.InvariantCultureIgnoreCase)),
            NamingCapitalization.LowerCase => parts.All(p => p.Equals(p, StringComparison.InvariantCultureIgnoreCase)),
            NamingCapitalization.Any => true,
            _ => false
        };
    }
}
