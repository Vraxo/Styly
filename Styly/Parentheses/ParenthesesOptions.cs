namespace Styly.Parentheses;

/// <summary>Opt-in, conservative parenthesis style rules.</summary>
public sealed class ParenthesesOptions
{
    public bool AddArithmeticClarity { get; set; }
    public bool AddRelationalClarity { get; set; }
    public bool AddOtherBinaryClarity { get; set; }
    public bool RemoveSimpleOperandParentheses { get; set; }
}
