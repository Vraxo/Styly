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

    /// <summary>Rules with an SDK or native fix, in stable order.</summary>
    public static IReadOnlyList<string> FixableRuleIds { get; } =
        Rules.Values.Where(rule => rule.OfferAutomaticFix)
            .Select(rule => rule.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

    /// <summary>Only rules with an SDK code-fix provider go to dotnet format.</summary>
    public static IReadOnlyList<string> SdkFixableRuleIds { get; } =
        FixableRuleIds.Where(id => Rules[id].OfferSdkFix).ToArray();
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
            ["xUnit1031"] = options.Testing.AvoidBlockingTaskOperations,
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

            if (action == "fix" && !Rules[id].OfferAutomaticFix)
            {
                throw new InvalidDataException($"{id} has no automatic fix; use off or check.");
            }
        }
    }

    /// <summary>
    /// Normalizes a <c>--only</c> selection to canonical fixable rule IDs, in stable order.
    /// Accepts repeated and comma-separated values, case-insensitively (e.g. <c>xunit1051</c>).
    /// </summary>
    public static IReadOnlyList<string> NormalizeOnly(IEnumerable<string>? onlyRuleIds)
    {
        if (onlyRuleIds is null)
        {
            return [];
        }

        HashSet<string> selected = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (string value in onlyRuleIds)
        {
            foreach (string part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!Rules.TryGetValue(part, out var rule))
                {
                    throw new InvalidDataException(
                        $"Unknown diagnostic rule '{part}' for --only. Fixable rules are: {string.Join(", ", FixableRuleIds)}.");
                }

                if (!rule.OfferAutomaticFix)
                {
                    throw new InvalidDataException(
                        $"{rule.Id} has no automatic fix; --only accepts only: {string.Join(", ", FixableRuleIds)}.");
                }

                selected.Add(rule.Id);
            }
        }

        return FixableRuleIds.Where(selected.Contains).ToArray();
    }

    public static IReadOnlyList<string> EnabledFixes(Core.DiagnosticOptions options, IEnumerable<string>? onlyRuleIds = null)
    {
        var actions = Actions(options);
        IReadOnlyList<string> only = NormalizeOnly(onlyRuleIds);
        if (only.Count > 0)
        {
            // `--only` scopes the run to the named rule(s) using their
            // .styly.toml preferences: only a rule already set to "fix" is
            // fixed ("check" is report-only, "off" is ignored), and no other
            // rule is fixed. The config file itself is never edited.
            return only.Where(id => actions[id] == "fix").ToArray();
        }

        return FixableRuleIds.Where(id => actions[id] == "fix").ToArray();
    }

    public static IReadOnlyList<DiagnosticFinding> EnabledFindings(string log, Core.DiagnosticOptions options, IEnumerable<string>? onlyRuleIds = null)
    {
        var actions = Actions(options);
        IReadOnlyList<string> only = NormalizeOnly(onlyRuleIds);
        if (only.Count > 0)
        {
            HashSet<string> selected = new(only, StringComparer.OrdinalIgnoreCase);
            return DiagnosticLog.Parse(log).Where(f => selected.Contains(f.Id) && actions[f.Id] != "off").ToArray();
        }

        return DiagnosticLog.Parse(log).Where(f => actions[f.Id] != "off").ToArray();
    }
}
