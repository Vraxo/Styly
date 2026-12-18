using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.ControlFlow;
using Styly.Core;

namespace Styly.Tests.ControlFlow;

public class ControlFlowBraceTests
{
    [Fact]
    public void ControlFlowBrace_AddsBracesToIfElseAndLoopsAndIsIdempotent()
    {
        const string source = "class C { void M(bool x) { if (x) A(); else B(); while (x) A(); for (;;) B(); } void A() {} void B() {} }";
        FormatOptions options = new() { ControlFlow = new() { Braces = BraceStyle.Always } };
        string result = CodeFormatter.Reformat(source, options);
        SyntaxNode root = CSharpSyntaxTree.ParseText(result).GetRoot();
        IfStatementSyntax conditional = Assert.Single(root.DescendantNodes().OfType<IfStatementSyntax>());
        Assert.IsType<BlockSyntax>(conditional.Statement);
        Assert.IsType<BlockSyntax>(conditional.Else!.Statement);
        Assert.IsType<BlockSyntax>(Assert.Single(root.DescendantNodes().OfType<WhileStatementSyntax>()).Statement);
        Assert.IsType<BlockSyntax>(Assert.Single(root.DescendantNodes().OfType<ForStatementSyntax>()).Statement);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void ControlFlowBrace_PreservesElseIfChainsAndTheirAssociation()
    {
        const string source = "class C { void M(bool a, bool b) { if (a) A(); else if (b) B(); else Cc(); } void A() {} void B() {} void Cc() {} }";
        FormatOptions options = new() { ControlFlow = new() { Braces = BraceStyle.Always } };
        SyntaxNode root = CSharpSyntaxTree.ParseText(CodeFormatter.Reformat(source, options)).GetRoot();
        IfStatementSyntax outer = root.DescendantNodes().OfType<IfStatementSyntax>().First();
        IfStatementSyntax inner = Assert.IsType<IfStatementSyntax>(outer.Else!.Statement);
        Assert.IsType<BlockSyntax>(outer.Statement);
        Assert.IsType<BlockSyntax>(inner.Statement);
        Assert.IsType<BlockSyntax>(inner.Else!.Statement);
    }

    [Fact]
    public void ControlFlowBrace_DefaultPreservesUnbracedStatementsAndCommentedStatementsAreSkipped()
    {
        const string source = "class C { void M(bool b) { if (b) A(); } void A() {} }";
        SyntaxNode normal = CSharpSyntaxTree.ParseText(CodeFormatter.Reformat(source, new())).GetRoot();
        Assert.IsNotType<BlockSyntax>(Assert.Single(normal.DescendantNodes().OfType<IfStatementSyntax>()).Statement);

        const string commented = "class C { void M(bool b) { if (b) /* keep */ A(); } void A() {} }";
        FormatOptions options = new() { ControlFlow = new() { Braces = BraceStyle.Always } };
        string result = CodeFormatter.Reformat(commented, options);
        SyntaxNode root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Contains("/* keep */", result);
        Assert.IsNotType<BlockSyntax>(Assert.Single(root.DescendantNodes().OfType<IfStatementSyntax>()).Statement);
    }

    [Fact]
    public void ControlFlowBrace_TomlSetsTheNativeOption()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.Equal(BraceStyle.Preserve, defaults.Format.ControlFlow.Braces);
        var configured = ConfigurationToml.Deserialize("[format.control_flow]\nbraces = 'always'");
        Assert.Equal(BraceStyle.Always, configured.Format.ControlFlow.Braces);
    }
}
