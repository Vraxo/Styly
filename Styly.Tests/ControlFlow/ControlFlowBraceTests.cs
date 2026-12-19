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
        IfStatementSyntax conditional = root.DescendantNodes().OfType<IfStatementSyntax>().Should().ContainSingle().Which;
        conditional.Statement.Should().BeOfType<BlockSyntax>();
        conditional.Else!.Statement.Should().BeOfType<BlockSyntax>();
        root.DescendantNodes().OfType<WhileStatementSyntax>().Should().ContainSingle().Which.Statement.Should().BeOfType<BlockSyntax>();
        root.DescendantNodes().OfType<ForStatementSyntax>().Should().ContainSingle().Which.Statement.Should().BeOfType<BlockSyntax>();
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void ControlFlowBrace_PreservesElseIfChainsAndTheirAssociation()
    {
        const string source = "class C { void M(bool a, bool b) { if (a) A(); else if (b) B(); else Cc(); } void A() {} void B() {} void Cc() {} }";
        FormatOptions options = new() { ControlFlow = new() { Braces = BraceStyle.Always } };
        SyntaxNode root = CSharpSyntaxTree.ParseText(CodeFormatter.Reformat(source, options)).GetRoot();
        IfStatementSyntax outer = root.DescendantNodes().OfType<IfStatementSyntax>().First();
        IfStatementSyntax inner = outer.Else!.Statement.Should().BeOfType<IfStatementSyntax>().Which;
        outer.Statement.Should().BeOfType<BlockSyntax>();
        inner.Statement.Should().BeOfType<BlockSyntax>();
        inner.Else!.Statement.Should().BeOfType<BlockSyntax>();
    }

    [Fact]
    public void ControlFlowBrace_DefaultPreservesUnbracedStatementsAndCommentedStatementsAreSkipped()
    {
        const string source = "class C { void M(bool b) { if (b) A(); } void A() {} }";
        SyntaxNode normal = CSharpSyntaxTree.ParseText(CodeFormatter.Reformat(source, new())).GetRoot();
        normal.DescendantNodes().OfType<IfStatementSyntax>().Should().ContainSingle().Which.Statement.Should().NotBeOfType<BlockSyntax>();

        const string commented = "class C { void M(bool b) { if (b) /* keep */ A(); } void A() {} }";
        FormatOptions options = new() { ControlFlow = new() { Braces = BraceStyle.Always } };
        string result = CodeFormatter.Reformat(commented, options);
        SyntaxNode root = CSharpSyntaxTree.ParseText(result).GetRoot();
        result.Should().Contain("/* keep */");
        root.DescendantNodes().OfType<IfStatementSyntax>().Should().ContainSingle().Which.Statement.Should().NotBeOfType<BlockSyntax>();
    }

    [Fact]
    public void ControlFlowBrace_TomlSetsTheNativeOption()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.ControlFlow.Braces.Should().Be(BraceStyle.Preserve);
        var configured = ConfigurationToml.Deserialize("[format.control_flow]\nbraces = 'always'");
        configured.Format.ControlFlow.Braces.Should().Be(BraceStyle.Always);
    }
}
