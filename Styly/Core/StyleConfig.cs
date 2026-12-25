using Styly.Naming;
using Styly.Checks;

namespace Styly.Core;

public class StylyConfig
{
    public CheckOptions Checks { get; set; } = new();
    public NamingOptions Naming { get; set; } = new();
    public DiagnosticOptions Diagnostics { get; set; } = new();
    public FormatOptions Format { get; set; } = new();
    public List<string> Include { get; set; } = [];
    public List<string> Exclude { get; set; } = [];
    public List<string> References { get; set; } = [];
}

public class DiagnosticOptions
{
    public NullabilityDiagnosticOptions Nullability { get; set; } = new();
    public CultureDiagnosticOptions Culture { get; set; } = new();
    public TypeDiagnosticOptions Types { get; set; } = new();
    public ApiDiagnosticOptions Api { get; set; } = new();
    public PublishingDiagnosticOptions Publishing { get; set; } = new();
    public TestingDiagnosticOptions Testing { get; set; } = new();
}

public class NullabilityDiagnosticOptions
{
    public string Assignment { get; set; } = "check";
    public string Dereference { get; set; } = "check";
    public string Argument { get; set; } = "check";
    public string ValueAccess { get; set; } = "check";
}

public class CultureDiagnosticOptions
{
    public string ExplicitFormatProvider { get; set; } = "check";
    public string ExplicitStringComparison { get; set; } = "check";
}

public class TypeDiagnosticOptions
{
    public string SealInternalTypes { get; set; } = "fix";
    public string UseConcreteTypes { get; set; } = "fix";
}

public class ApiDiagnosticOptions
{
    public string SpecificExceptions { get; set; } = "check";
    public string HiddenBaseMembers { get; set; } = "check";
}

public class PublishingDiagnosticOptions
{
    public string SingleFilePublishLayout { get; set; } = "check";
}

public class TestingDiagnosticOptions
{
    public string AvoidBlockingTaskOperations { get; set; } = "fix";
    public string UseTestCancellationToken { get; set; } = "fix";
    public string UseCollectionAssertions { get; set; } = "fix";
}
