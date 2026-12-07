using Styly.Diagnostics;

namespace Styly.Nullability;

public static class NullabilityDiagnostics
{
    public static IEnumerable<DiagnosticAdvice> Rules =>
    [
        new("CS8600", "Check the nullable source: use a nullable destination, a meaningful fallback, or a guard. Styly does not insert null-forgiving operators.", false),
        new("CS8602", "Guard or narrow the possibly-null receiver before dereferencing it; choose the appropriate failure behavior.", false),
        new("CS8604", "Prove the argument non-null, handle the null case, or correct the callee's nullable contract.", false),
        new("CS8629", "Check HasValue or pattern-match the nullable value before accessing Value; do not invent a default.", false)
    ];
}
