namespace Styly.Checks;

/// <summary>Individually configurable, report-only native checks.</summary>
public sealed class CheckOptions
{
    public CheckSeverity Formatting { get; set; } = CheckSeverity.Warning;
    public CheckSeverity AvoidPrimaryConstructors { get; set; }
    public CheckSeverity PreferTopLevelEntryPoint { get; set; }
    public CheckSeverity PreferDedicatedLock { get; set; }
    public CheckSeverity IgnoredInvocationResult { get; set; }
    public CheckSeverity PreferCollectionExpression { get; set; }
    public CheckSeverity PreferAutoProperty { get; set; }
    public CheckSeverity PreferConditionalDelegateInvocation { get; set; }
    public CheckSeverity NamespaceMatchesFolder { get; set; }
    public string NamespaceFolderRoot { get; set; } = "";
    public CheckSeverity UnusedPrivateStaticParameter { get; set; }

    public bool HasNativeChecks() => AvoidPrimaryConstructors != CheckSeverity.Off || PreferTopLevelEntryPoint != CheckSeverity.Off ||
        PreferDedicatedLock != CheckSeverity.Off || IgnoredInvocationResult != CheckSeverity.Off || PreferCollectionExpression != CheckSeverity.Off ||
        PreferAutoProperty != CheckSeverity.Off || PreferConditionalDelegateInvocation != CheckSeverity.Off || NamespaceMatchesFolder != CheckSeverity.Off ||
        UnusedPrivateStaticParameter != CheckSeverity.Off;
}

public enum CheckSeverity { Off, Suggestion, Warning, Error }
public sealed record NativeFinding(CheckSeverity Severity, string Message, int Line, int Column);
