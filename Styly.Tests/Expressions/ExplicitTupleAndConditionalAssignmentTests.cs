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
        Assert.Contains("t.count", text);
        Assert.Contains("t.total", text);
        Assert.Contains("nameof(t.Item1)", text);
        Assert.Contains("/*keep*/", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void ExplicitTupleAndConditionalAssignment_UsesEscapedTupleElementName()
    {
        const string source = "class C { int M((int @class, int x) t) => t.Item1; }";
        FormatOptions o = new(); o.Expressions.PreferExplicitTupleElementNames = true;
        string text = CodeFormatter.Reformat(source, o);
        Assert.Contains("t.@class", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void ExplicitTupleAndConditionalAssignment_ConvertsOnlyLocalBooleanAssignmentsWithSimpleBooleanConditions()
    {
        const string source = "class C { bool Property { get; set; } void M(bool b) { bool x = false; x = b ? true : false; Property = b ? true : false; x = /*keep*/ b ? true : false; } }";
        FormatOptions o = new(); o.Expressions.PreferIfOverBooleanConditionalAssignment = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        Assert.Single(root.DescendantNodes().OfType<IfStatementSyntax>());
        Assert.Equal(2, root.DescendantNodes().OfType<ConditionalExpressionSyntax>().Count());
        Assert.Contains("/*keep*/", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void ExplicitTupleAndConditionalAssignment_OptionsDefaultOffAndCanBeReadFromToml()
    {
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Expressions.PreferExplicitTupleElementNames);
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_explicit_tuple_element_names = true\nprefer_if_over_boolean_conditional_assignment = true");
        Assert.True(config.Format.Expressions.PreferExplicitTupleElementNames);
        Assert.True(config.Format.Expressions.PreferIfOverBooleanConditionalAssignment);
    }
}
