using Styly.Diagnostics;

namespace Styly.Publishing;

public static class PublishingDiagnostics
{
    public static DiagnosticAdvice Rule => new("NETSDK1236",
        "This is a single-file publishing/SDK warning, not a C# rewrite. Check SDK/package compatibility and verify MSBuild BuildHost runtimeconfig/deps files in the published layout. Do not suppress or remove these files blindly. Analyze a publish log with --log.", false);
}
