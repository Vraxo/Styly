namespace Styly.Checks;

/// <summary>Individually configurable, report-only native checks.</summary>
public sealed class CheckOptions
{
    public CheckCategoryOptions Categories { get; set; } = new();
    public CheckSeverity PreferDeconstructedTuple { get; set; }
    public CheckSeverity PreferLocalFunction { get; set; }
    public CheckSeverity PreferUtf8StringLiteral { get; set; }
    public CheckSeverity PreferCollectionCountOverAny { get; set; }
    public CheckSeverity AvoidThrowingSystemException { get; set; }
    public CheckSeverity PreferXunitSinglePredicate { get; set; }
    public CheckSeverity PreferXunitTestCancellationToken { get; set; }
    public CheckSeverity MissingEnumSwitchCases { get; set; }
    public CheckSeverity RequireDefaultEnumSwitchCase { get; set; }
    public CheckSeverity MissingEnumSwitchExpressionArms { get; set; }
    public CheckSeverity Formatting { get; set; } = CheckSeverity.Warning;
    public CheckSeverity AvoidPrimaryConstructors { get; set; }
    public CheckSeverity PreferTopLevelEntryPoint { get; set; }
    public CheckSeverity PreferDedicatedLock { get; set; }
    public CheckSeverity IgnoredInvocationResult { get; set; }
    public CheckSeverity PreferCollectionExpression { get; set; }
    public CheckSeverity PreferCollectionExpressionForArrayToList { get; set; }
    public CheckSeverity PreferCollectionExpressionForEnumerableToArrayReturn { get; set; }
    public CheckSeverity PreferAutoProperty { get; set; }
    public CheckSeverity PreferConditionalDelegateInvocation { get; set; }
    public CheckSeverity NamespaceMatchesFolder { get; set; }
    public string NamespaceFolderRoot { get; set; } = "";
    public CheckSeverity UnusedPrivateStaticParameter { get; set; }

    public bool HasNativeChecks() => PreferDeconstructedTuple != CheckSeverity.Off || PreferLocalFunction != CheckSeverity.Off ||
        PreferUtf8StringLiteral != CheckSeverity.Off || PreferCollectionCountOverAny != CheckSeverity.Off || AvoidThrowingSystemException != CheckSeverity.Off || PreferXunitSinglePredicate != CheckSeverity.Off || PreferXunitTestCancellationToken != CheckSeverity.Off || MissingEnumSwitchCases != CheckSeverity.Off || RequireDefaultEnumSwitchCase != CheckSeverity.Off || MissingEnumSwitchExpressionArms != CheckSeverity.Off || AvoidPrimaryConstructors != CheckSeverity.Off || PreferTopLevelEntryPoint != CheckSeverity.Off ||
        PreferDedicatedLock != CheckSeverity.Off || IgnoredInvocationResult != CheckSeverity.Off || PreferCollectionExpression != CheckSeverity.Off || PreferCollectionExpressionForArrayToList != CheckSeverity.Off || PreferCollectionExpressionForEnumerableToArrayReturn != CheckSeverity.Off ||
        PreferAutoProperty != CheckSeverity.Off || PreferConditionalDelegateInvocation != CheckSeverity.Off || NamespaceMatchesFolder != CheckSeverity.Off ||
        UnusedPrivateStaticParameter != CheckSeverity.Off;
}

public enum CheckSeverity { Off, Suggestion, Warning, Error }
public enum CheckCategory { Style, Performance, Naming }
public enum CategorySeverity { Inherit, Off, Suggestion, Warning, Error }

/// <summary>Optional severity overrides for enabled native checks; these do not enable a rule.</summary>
public sealed class CheckCategoryOptions
{
    public CategorySeverity Default { get; set; }
    public CategorySeverity Style { get; set; }
    public CategorySeverity Performance { get; set; }
    public CategorySeverity Naming { get; set; }

    public CheckSeverity Apply(CheckSeverity individual, CheckCategory category)
    {
        if (individual == CheckSeverity.Off) return CheckSeverity.Off;
        CategorySeverity selected = category switch { CheckCategory.Style => Style, CheckCategory.Performance => Performance, CheckCategory.Naming => Naming, _ => CategorySeverity.Inherit };
        if (selected == CategorySeverity.Inherit) selected = Default;
        return selected switch
        {
            CategorySeverity.Off => CheckSeverity.Off,
            CategorySeverity.Suggestion => CheckSeverity.Suggestion,
            CategorySeverity.Warning => CheckSeverity.Warning,
            CategorySeverity.Error => CheckSeverity.Error,
            _ => individual
        };
    }
}
public sealed record NativeFinding(CheckSeverity Severity, string Message, int Line, int Column, CheckCategory Category = CheckCategory.Style);
