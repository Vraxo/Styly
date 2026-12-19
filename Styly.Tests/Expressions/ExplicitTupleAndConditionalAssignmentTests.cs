using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class ExplicitTupleAndConditionalAssignmentTests
{
    [Fact]
    public void ExplicitTupleAndConditionalAssignment_UsesResolvedTupleElementNamesButNotNameofOrComments()
    {
        const string source = "class C { int M((int count, int total) t) => t.Item1 + t.Item2; string N((int count, int total) t) => nameof(t.Item1); int P((int count, int total) t) => t./*keep*/Item1; }";
        FormatOptions o = new(); o.Expressions.PreferExplicitTupleElementNames = true;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("t.count");
        text.Should().Contain("t.total");
        text.Should().Contain("nameof(t.Item1)");
        text.Should().Contain("/*keep*/");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void ExplicitTupleAndConditionalAssignment_UsesEscapedTupleElementName()
    {
        const string source = "class C { int M((int @class, int x) t) => t.Item1; }";
        FormatOptions o = new(); o.Expressions.PreferExplicitTupleElementNames = true;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("t.@class");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void ExplicitTupleAndConditionalAssignment_ConvertsOnlyLocalBooleanAssignmentsWithSimpleBooleanConditions()
    {
        const string source = "class C { bool Property { get; set; } void M(bool b) { bool x = false; x = b ? true : false; Property = b ? true : false; x = /*keep*/ b ? true : false; } }";
        FormatOptions o = new(); o.Expressions.PreferIfOverBooleanConditionalAssignment = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        root.DescendantNodes().OfType<IfStatementSyntax>().Should().ContainSingle();
        root.DescendantNodes().OfType<ConditionalExpressionSyntax>().Count().Should().Be(2);
        text.Should().Contain("/*keep*/");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void ExplicitTupleAndConditionalAssignment_OptionsDefaultOffAndCanBeReadFromToml()
    {
        ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Expressions.PreferExplicitTupleElementNames.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_explicit_tuple_element_names = true\nprefer_if_over_boolean_conditional_assignment = true");
        config.Format.Expressions.PreferExplicitTupleElementNames.Should().BeTrue();
        config.Format.Expressions.PreferIfOverBooleanConditionalAssignment.Should().BeTrue();
    }
}
