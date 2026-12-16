namespace Styly.Qualification;

/// <summary>Opt-in removal of redundant this-qualification.</summary>
public sealed class QualificationOptions
{
    public bool OmitThisForFields { get; set; }
    public bool OmitThisForProperties { get; set; }
    public bool OmitThisForMethods { get; set; }
    public bool OmitThisForEvents { get; set; }
}
