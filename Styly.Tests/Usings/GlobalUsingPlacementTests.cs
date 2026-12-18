using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Usings;

public class GlobalUsingPlacementTests
{
    [Fact]
    public void GlobalUsingPlacement_MovesOnlyGlobalQualifiedImportsWhenNoMemberNameCanRebind()
    {
        const string source = "namespace N { using global::System; class C { int x; void M() {} } }";
        FormatOptions o = new(); o.Usings.MoveGlobalQualifiedOutsideNamespace = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = (CompilationUnitSyntax)CSharpSyntaxTree.ParseText(text).GetRoot();
        Assert.Single(root.Usings);
        Assert.Empty(root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().Single().Usings);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Theory]
    [InlineData("namespace N { using System; class C {} }")]
    [InlineData("namespace N { using global::System; class C { Console c; } }")]
    [InlineData("namespace N { using global::System; class C {} } namespace Other {}")]
    [InlineData("namespace N { using global::System; /* keep */ class C {} }")]
    public void GlobalUsingPlacement_LeavesPotentialBindingChangesAndCommentsAlone(string source)
    {
        FormatOptions o = new(); o.Usings.MoveGlobalQualifiedOutsideNamespace = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = (CompilationUnitSyntax)CSharpSyntaxTree.ParseText(text).GetRoot();
        Assert.Empty(root.Usings);
    }

    [Fact]
    public void GlobalUsingPlacement_SettingIsOptInAndTomlConfigurable()
    {
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Usings.MoveGlobalQualifiedOutsideNamespace);
        Assert.True(ConfigurationToml.Deserialize("[format.usings]\nmove_global_qualified_outside_namespace = true").Format.Usings.MoveGlobalQualifiedOutsideNamespace);
    }
}
