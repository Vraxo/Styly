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
}
