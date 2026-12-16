namespace Styly.Spacing;

public class SpacingOptions
{
    public bool IndentLabelsOneLevelLess { get; set; }
    public bool EmptyLineBeforeControlFlow { get; set; }
    public bool EmptyLineAfterControlFlow { get; set; }
    public bool EmptyLineAroundMultiLineExpression { get; set; } = true;
}