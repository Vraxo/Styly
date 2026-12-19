using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Spacing;

public class LabelIndentTests
{
    [Fact]
    public void LabelIndent_OutdentsLabelsRelativeToOtherStatements()
    {
        const string source = "class C { void M() { Label: System.Console.WriteLine(1); System.Console.WriteLine(2); } }";
        FormatOptions o = new(); o.Spacing.IndentLabelsOneLevelLess = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        var label = root.DescendantNodes().OfType<LabeledStatementSyntax>().Single();
        label.Identifier.GetLocation().GetLineSpan().StartLinePosition.Character.Should().Be(4);
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void LabelIndent_OptionDefaultsOffAndParses()
    {
        ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Spacing.IndentLabelsOneLevelLess.Should().BeFalse();
        ConfigurationToml.Deserialize("[format.spacing]\nindent_labels_one_level_less = true").Format.Spacing.IndentLabelsOneLevelLess.Should().BeTrue();
    }
}
