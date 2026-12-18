using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class CompoundAssignmentTests
{
    [Fact]
    public void CompoundAssignment_SimplifiesMatchingIntegralLocalAndParameterAssignments()
    {
        const string source = "class C { void M(int x, int y) { int a = 0; a = a + y; x = x - y; } }";
        FormatOptions options = new();
        options.Expressions.PreferCompoundAssignment = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        var assignments = root.DescendantNodes().OfType<AssignmentExpressionSyntax>().ToArray();
        Assert.Contains(assignments, a => a.IsKind(SyntaxKind.AddAssignmentExpression));
        Assert.Contains(assignments, a => a.IsKind(SyntaxKind.SubtractAssignmentExpression));
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void CompoundAssignment_SkipsFieldsOtherTypesDifferentSymbolsAndComments()
    {
        const string source = "class C { int field; void M(int x, int y, double d) { field = field + x; d = d + d; x = y + x; x = x + /*keep*/ y; } }";
        FormatOptions options = new();
        options.Expressions.PreferCompoundAssignment = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Equal(4, root.DescendantNodes().OfType<AssignmentExpressionSyntax>().Count(a => a.IsKind(SyntaxKind.SimpleAssignmentExpression)));
        Assert.Contains("/*keep*/", result);
    }

    [Fact]
    public void CompoundAssignment_RuleIsOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.False(defaults.Format.Expressions.PreferCompoundAssignment);
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_compound_assignment = true");
        Assert.True(config.Format.Expressions.PreferCompoundAssignment);
    }
}
