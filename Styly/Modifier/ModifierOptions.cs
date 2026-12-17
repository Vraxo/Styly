namespace Styly.Modifier;

public class ModifiersOptions
{
    public bool AddInternalToTopLevelTypes { get; set; }
    public bool PreferReadonlyEmptyStructs { get; set; }
    public bool PreferReadonlyUnusedPrivateFields { get; set; }
    public bool PreferReadonlyUnmodifiedPrivateIntegerFields { get; set; }
    public bool PreferReadonlyLiteralStructMembers { get; set; }
    public bool MakeStaticWhenPossible { get; set; }
}