namespace Styly.Core;

public class StylyConfig
{
    public DiagnosticOptions Diagnostics { get; set; } = new();
    public FormatOptions Format { get; set; } = new();
    public List<string> Include { get; set; } = [];
    public List<string> Exclude { get; set; } = [];
    public List<string> References { get; set; } = [];
}

public class DiagnosticOptions
{
    public string NullableAssignment { get; set; } = "check";
    public string NullableDereference { get; set; } = "check";
    public string NullableArgument { get; set; } = "check";
    public string NullableValueAccess { get; set; } = "check";
    public string ExplicitFormatProvider { get; set; } = "check";
    public string ExplicitStringComparison { get; set; } = "check";
    public string SealInternalTypes { get; set; } = "fix";
    public string UseConcreteTypes { get; set; } = "fix";
    public string SpecificExceptions { get; set; } = "check";
    public string HiddenBaseMembers { get; set; } = "check";
    public string SingleFilePublishLayout { get; set; } = "check";
    public string UseTestCancellationToken { get; set; } = "fix";
    public string UseCollectionAssertions { get; set; } = "fix";
}
