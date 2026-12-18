using Styly.Cli;
using Styly.Core;
using Styly.LogicalExpression;

namespace Styly.Tests.LogicalExpression;

public class OperatorPlacementTests
{
    [Theory]
    [InlineData(OperatorPlacement.BeginningOfLine)]
    [InlineData(OperatorPlacement.EndOfLine)]
    public void OperatorPlacement_WrapsLogicalOperatorsInSelectedPositionAndIsIdempotent(OperatorPlacement placement)
    {
        const string source = "class C { bool M(bool a, bool b, bool c) => a && b || c; }";
        FormatOptions o = new(); o.LogicalExpressions.Style = LogicalExpressionStyle.MultiLine; o.LogicalExpressions.OperatorPlacement = placement;
        string text = CodeFormatter.Reformat(source, o);
        if (placement == OperatorPlacement.BeginningOfLine) Assert.Matches(@"\r?\n\s*&& ", text);
        else Assert.Matches(@"&&\r?\n", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void OperatorPlacement_DoesNotRemoveCommentsAndReadsConfig()
    {
        const string source = "class C { bool M(bool a, bool b) => a /* keep */ && b; }";
        var config = ConfigurationToml.Deserialize("[format.logical_expressions]\nstyle = 'multi_line'\noperator_placement = 'end_of_line'");
        Assert.Equal(OperatorPlacement.EndOfLine, config.Format.LogicalExpressions.OperatorPlacement);
        Assert.Contains("/* keep */", CodeFormatter.Reformat(source, config.Format));
    }
}
