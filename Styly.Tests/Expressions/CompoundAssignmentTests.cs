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
        assignments.Should().Contain(a => a.IsKind(SyntaxKind.AddAssignmentExpression));
        assignments.Should().Contain(a => a.IsKind(SyntaxKind.SubtractAssignmentExpression));
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void CompoundAssignment_SkipsFieldsOtherTypesDifferentSymbolsAndComments()
    {
        const string source = "class C { int field; void M(int x, int y, double d) { field = field + x; d = d + d; x = y + x; x = x + /*keep*/ y; } }";
        FormatOptions options = new();
        options.Expressions.PreferCompoundAssignment = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<AssignmentExpressionSyntax>().Count(a => a.IsKind(SyntaxKind.SimpleAssignmentExpression)).Should().Be(4);
        result.Should().Contain("/*keep*/");
    }

    [Fact]
    public void CompoundAssignment_RuleIsOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.Expressions.PreferCompoundAssignment.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_compound_assignment = true");
        config.Format.Expressions.PreferCompoundAssignment.Should().BeTrue();
    }
}
