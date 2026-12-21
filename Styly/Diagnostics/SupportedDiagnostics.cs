using Styly.Culture;
using Styly.Exceptions;
using Styly.Inheritance;
using Styly.Modifier;
using Styly.Nullability;
using Styly.Publishing;
using Styly.ReturnType;
using Styly.Testing;

namespace Styly.Diagnostics;

public static class SupportedDiagnostics
{
    public static IReadOnlyDictionary<string, DiagnosticAdvice> Rules { get; } =
        NullabilityDiagnostics.Rules.Concat(CultureDiagnostics.Rules)
            .Concat([SealingDiagnostics.Rule, ReturnTypeDiagnostics.Rule,
                ExceptionDiagnostics.Rule, InheritanceDiagnostics.Rule, PublishingDiagnostics.Rule])
            .Concat(XunitDiagnostics.Rules)
            .ToDictionary(rule => rule.Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>Rule IDs whose SDK fix is offered by <c>styly fix</c>, in stable order.</summary>
    public static IReadOnlyList<string> FixableRuleIds { get; } =
        Rules.Values.Where(rule => rule.OfferSdkFix)
            .Select(rule => rule.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    private static IReadOnlyDictionary<string, string> Actions(Core.DiagnosticOptions options)
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["CS8600"] = options.Nullability.Assignment,
            ["CS8602"] = options.Nullability.Dereference,
            ["CS8604"] = options.Nullability.Argument,
            ["CS8629"] = options.Nullability.ValueAccess,
            ["CA1305"] = options.Culture.ExplicitFormatProvider,
            ["CA1310"] = options.Culture.ExplicitStringComparison,
            ["CA1852"] = options.Types.SealInternalTypes,
            ["CA1859"] = options.Types.UseConcreteTypes,
            ["CA2201"] = options.Api.SpecificExceptions,
            ["CA1061"] = options.Api.HiddenBaseMembers,
            ["NETSDK1236"] = options.Publishing.SingleFilePublishLayout,
            ["xUnit1051"] = options.Testing.UseTestCancellationToken,
            ["xUnit2017"] = options.Testing.UseCollectionAssertions,
        };
    }

    public static void ValidateOptions(Core.DiagnosticOptions options)
    {
        foreach (var (id, action) in Actions(options))
        {
            if (action is not ("off" or "check" or "fix"))
            {
                throw new InvalidDataException($"Invalid action '{action}' for {id}; use off, check, or fix.");
            }

            if (action == "fix" && !Rules[id].OfferSdkFix)
            {
                throw new InvalidDataException($"{id} has no automatic fix; use off or check.");
            }
        }
    }

    public static IReadOnlyList<string> EnabledFixes(Core.DiagnosticOptions options)
    {
        var actions = Actions(options);
        return FixableRuleIds.Where(id => actions[id] == "fix").ToArray();
    }

    public static IReadOnlyList<DiagnosticFinding> EnabledFindings(string log, Core.DiagnosticOptions options)
    {
        var actions = Actions(options);
        return DiagnosticLog.Parse(log).Where(f => actions[f.Id] != "off").ToArray();
    }
}
