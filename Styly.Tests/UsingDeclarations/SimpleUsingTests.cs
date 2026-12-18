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
        Assert.Single(root.DescendantNodes().OfType<LocalDeclarationStatementSyntax>().Where(x => x.UsingKeyword != default));
        Assert.Equal(2, root.DescendantNodes().OfType<UsingStatementSyntax>().Count());
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }
}
