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
        if (placement == OperatorPlacement.BeginningOfLine)
        {
            text.Should().MatchRegex(@"\r?\n\s*&& ");
        }
        else
        {
            text.Should().MatchRegex(@"&&\r?\n");
        }

        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void OperatorPlacement_DoesNotRemoveCommentsAndReadsConfig()
    {
        const string source = "class C { bool M(bool a, bool b) => a /* keep */ && b; }";
        var config = ConfigurationToml.Deserialize("[format.logical_expressions]\nstyle = 'multi_line'\noperator_placement = 'end_of_line'");
        config.Format.LogicalExpressions.OperatorPlacement.Should().Be(OperatorPlacement.EndOfLine);
        CodeFormatter.Reformat(source, config.Format).Should().Contain("/* keep */");
    }
}
