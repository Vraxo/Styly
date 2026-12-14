namespace Styly.RecordParameters;

/// <summary>Controls primary-constructor parameter lists on record declarations.</summary>
public class RecordParameterOptions
{
    public RecordParameterStyle Style { get; set; } = RecordParameterStyle.Preserve;
}

public enum RecordParameterStyle
{
    Preserve,
    SingleLine,
    MultiLine
}
