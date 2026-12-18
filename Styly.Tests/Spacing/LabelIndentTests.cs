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
        Assert.Equal(4, label.Identifier.GetLocation().GetLineSpan().StartLinePosition.Character);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void LabelIndent_OptionDefaultsOffAndParses()
    {
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Spacing.IndentLabelsOneLevelLess);
        Assert.True(ConfigurationToml.Deserialize("[format.spacing]\nindent_labels_one_level_less = true").Format.Spacing.IndentLabelsOneLevelLess);
    }
}
