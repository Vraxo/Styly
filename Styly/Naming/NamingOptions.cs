namespace Styly.Naming;

/// <summary>Opt-in, source-level naming checks. Styly does not rename symbols.</summary>
public sealed class NamingOptions
{
    public NativeNamingRule Interfaces { get; set; } = new() { IncludeInterfaces = true, RequiredPrefix = "I" };
    public NativeNamingRule Types { get; set; } = new() { IncludeClasses = true, IncludeStructs = true, IncludeInterfaces = true, IncludeEnums = true };
    public NativeNamingRule Members { get; set; } = new() { IncludeMethods = true, IncludeProperties = true, IncludeEvents = true };
    public TestMethodNamingOptions TestMethods { get; set; } = new();
    public bool HasEnabledRules()
    {
        return CheckInterfacePrefix || CheckTypesPascalCase || CheckMembersPascalCase ||
        Interfaces.Severity != NamingSeverity.Off || Types.Severity != NamingSeverity.Off || Members.Severity != NamingSeverity.Off ||
        TestMethods.Severity != NamingSeverity.Off;
    }

    public bool CheckInterfacePrefix { get; set; }
    public string InterfacePrefix { get; set; } = "I";
    public bool CheckTypesPascalCase { get; set; }
    public bool CheckMembersPascalCase { get; set; }
}

/// <summary>An independent naming rule with explicit scope, severity and style.</summary>
public sealed class NativeNamingRule
{
    public NamingSeverity Severity { get; set; }
    public bool IncludeClasses { get; set; }
    public bool IncludeStructs { get; set; }
    public bool IncludeInterfaces { get; set; }
    public bool IncludeEnums { get; set; }
    public bool IncludeMethods { get; set; }
    public bool IncludeProperties { get; set; }
    public bool IncludeEvents { get; set; }
    public bool IncludePublic { get; set; } = true;
    public bool IncludeInternal { get; set; } = true;
    public bool IncludePrivate { get; set; } = true;
    public bool IncludeProtected { get; set; } = true;
    public bool IncludeProtectedInternal { get; set; } = true;
    public bool IncludePrivateProtected { get; set; } = true;
    public List<string> RequiredModifiers { get; set; } = [];
    public string RequiredPrefix { get; set; } = "";
    public string RequiredSuffix { get; set; } = "";
    public string WordSeparator { get; set; } = "";
    public NamingCapitalization Capitalization { get; set; } = NamingCapitalization.PascalCase;
}

/// <summary>Configures the optional xUnit test-method naming convention.</summary>
public sealed class TestMethodNamingOptions
{
    public NamingSeverity Severity { get; set; } = NamingSeverity.Off;
    public TestMethodNamingStyle Style { get; set; } = TestMethodNamingStyle.UnitOfWorkScenarioExpectedResult;
}

public enum NamingSeverity { Off, Suggestion, Warning, Error }
public enum NamingCapitalization { PascalCase, CamelCase, UpperCase, LowerCase, Any }
public enum TestMethodNamingStyle { UnitOfWorkScenarioExpectedResult }
