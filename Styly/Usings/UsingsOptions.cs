namespace Styly.Usings;

public class UsingsOptions
{
    public UsingSortOrder Sort { get; set; } = UsingSortOrder.None;
    public bool MoveGlobalQualifiedOutsideNamespace { get; set; }
    public bool RemoveUnused { get; set; }
}