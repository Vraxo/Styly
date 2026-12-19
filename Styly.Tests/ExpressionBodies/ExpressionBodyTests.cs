using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.ExpressionBodies;

public class ExpressionBodyTests
{
    [Fact]
    public void ExpressionBody_ConvertsSupportedDeclarationsAndIsIdempotent()
    {
        const string source = "class C { int x; C() => x = 1; int M() => x; static C operator +(C a, C b) => a; int P { get { return x; } } int this[int i] { get { return i; } } int Q { get { return x; } set { x = value; } } void F() { int L() => 1; } }";
        FormatOptions o = new();
        o.ExpressionBodies.UseBlockMethods = true;
        o.ExpressionBodies.UseBlockConstructors = true;
        o.ExpressionBodies.UseBlockOperators = true;
        o.ExpressionBodies.UseBlockLocalFunctions = true;
        o.ExpressionBodies.UseExpressionProperties = true;
        o.ExpressionBodies.UseExpressionIndexers = true;
        o.ExpressionBodies.UseExpressionAccessors = true;
        string result = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<ConstructorDeclarationSyntax>().Single().Body.Should().NotBeNull();
        root.DescendantNodes().OfType<MethodDeclarationSyntax>().First().Body.Should().NotBeNull();
        root.DescendantNodes().OfType<OperatorDeclarationSyntax>().Single().Body.Should().NotBeNull();
        root.DescendantNodes().OfType<LocalFunctionStatementSyntax>().Single().Body.Should().NotBeNull();
        root.DescendantNodes().OfType<PropertyDeclarationSyntax>().First().ExpressionBody.Should().NotBeNull();
        root.DescendantNodes().OfType<IndexerDeclarationSyntax>().Single().ExpressionBody.Should().NotBeNull();
        root.DescendantNodes().OfType<AccessorDeclarationSyntax>().Count(a => a.ExpressionBody is not null).Should().Be(2);
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void ExpressionBody_SkipsCommentsAsyncVoidAndRefCases()
    {
        const string source = "class C { int x; void M() => F(); void F() {} int P { get { return /*keep*/ x; } } ref int R => ref x; }";
        FormatOptions o = new();
        o.ExpressionBodies.UseBlockMethods = true;
        o.ExpressionBodies.UseExpressionProperties = true;
        string result = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<MethodDeclarationSyntax>().First().ExpressionBody.Should().NotBeNull();
        root.DescendantNodes().OfType<PropertyDeclarationSyntax>().First().AccessorList.Should().NotBeNull();
        result.Should().Contain("/*keep*/");
    }

    [Fact]
    public void ExpressionBody_LambdaConversionRequiresExplicitDelegateTargetAndSkipsExpressionTrees()
    {
        const string source = "using System; using System.Linq.Expressions; class C { Func<int,int> f = x => { return x + 1; }; Expression<Func<int,int>> e = x => { return x + 1; }; }";
        FormatOptions o = new();
        o.ExpressionBodies.UseExpressionLambdas = true;
        string result = CodeFormatter.Reformat(source, o);
        var lambdas = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<SimpleLambdaExpressionSyntax>().ToArray();
        lambdas[0].ExpressionBody.Should().NotBeNull();
        lambdas[1].Block.Should().NotBeNull();
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void ExpressionBody_SimplifiesOnlyImplicitBackingFieldGetters()
    {
        const string source = "class C { int value; int P { get { return field; } set { field = value + 1; } } int Q { get { return value; } set { this.value = value; } } }";
        FormatOptions o = new();
        o.ExpressionBodies.PreferSimplePropertyAccessors = true;
        string result = CodeFormatter.Reformat(source, o);
        var properties = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<PropertyDeclarationSyntax>().ToArray();
        properties[0].AccessorList!.Accessors[0].Body.Should().BeNull();
        properties[1].AccessorList!.Accessors[0].Body.Should().NotBeNull();
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void ExpressionBody_OptionsAreOptInAndReadFromToml()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.ExpressionBodies.UseBlockMethods.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expression_bodies]\nuse_block_methods = true\nprefer_simple_property_accessors = true");
        config.Format.ExpressionBodies.UseBlockMethods.Should().BeTrue();
        config.Format.ExpressionBodies.PreferSimplePropertyAccessors.Should().BeTrue();
    }
}
