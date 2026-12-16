namespace Styly.ControlFlow;

/// <summary>Controls conservative changes to control-flow statements.</summary>
public sealed class ControlFlowOptions
{
    public BraceStyle Braces { get; set; } = BraceStyle.Preserve;
}

public enum BraceStyle
{
    Preserve,
    Always
}
