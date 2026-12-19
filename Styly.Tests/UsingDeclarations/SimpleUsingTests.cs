using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Core;

namespace Styly.Tests.UsingDeclarations;

public class SimpleUsingTests
{
    [Fact]
    public void SimpleUsing_ConvertsOnlyEmptyLastUsingInBlock()
    {
        const string source = "using System.IO; class C { void M() { using (var a = new MemoryStream()) { } } void N() { using (var b = new MemoryStream()) { } M(); } void O() { using (var c = new MemoryStream()) { M(); } } }";
        FormatOptions o = new();
        o.Expressions.PreferSimpleUsingStatement = true;
        string result = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<LocalDeclarationStatementSyntax>().Where(x => x.UsingKeyword != default).Should().ContainSingle();
        root.DescendantNodes().OfType<UsingStatementSyntax>().Count().Should().Be(2);
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }
}
