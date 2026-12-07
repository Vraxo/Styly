using Styly.Culture;
using Styly.Exceptions;
using Styly.Inheritance;
using Styly.Modifier;
using Styly.Nullability;
using Styly.Publishing;
using Styly.ReturnType;

namespace Styly.Diagnostics;

public static class SupportedDiagnostics
{
    public static IReadOnlyDictionary<string, DiagnosticAdvice> Rules { get; } =
        NullabilityDiagnostics.Rules.Concat(CultureDiagnostics.Rules)
            .Concat([SealingDiagnostics.Rule, ReturnTypeDiagnostics.Rule,
                ExceptionDiagnostics.Rule, InheritanceDiagnostics.Rule, PublishingDiagnostics.Rule])
            .ToDictionary(rule => rule.Id, StringComparer.Ordinal);
}
