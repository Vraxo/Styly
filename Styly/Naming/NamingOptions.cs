namespace Styly.Naming;

/// <summary>Opt-in, source-level naming checks. Styly does not rename symbols.</summary>
public sealed class NamingOptions
{
    public bool CheckInterfacePrefix { get; set; }
    public string InterfacePrefix { get; set; } = "I";
    public bool CheckTypesPascalCase { get; set; }
    public bool CheckMembersPascalCase { get; set; }
}
