using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.ExpressionBodies;

public class ExpressionBodyTests
{
    [Fact]
    public void ConvertsSupportedDeclarationsAndIsIdempotent()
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
        Assert.NotNull(root.DescendantNodes().OfType<ConstructorDeclarationSyntax>().Single().Body);
        Assert.NotNull(root.DescendantNodes().OfType<MethodDeclarationSyntax>().First().Body);
        Assert.NotNull(root.DescendantNodes().OfType<OperatorDeclarationSyntax>().Single().Body);
        Assert.NotNull(root.DescendantNodes().OfType<LocalFunctionStatementSyntax>().Single().Body);
        Assert.NotNull(root.DescendantNodes().OfType<PropertyDeclarationSyntax>().First().ExpressionBody);
        Assert.NotNull(root.DescendantNodes().OfType<IndexerDeclarationSyntax>().Single().ExpressionBody);
        Assert.Equal(2, root.DescendantNodes().OfType<AccessorDeclarationSyntax>().Count(a => a.ExpressionBody is not null));
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void SkipsCommentsAsyncAndRefCases()
    {
        const string source = "class C { int x; void M() => F(); void F() {} int P { get { return /*keep*/ x; } } ref int R => ref x; }";
        FormatOptions o = new();
        o.ExpressionBodies.UseBlockMethods = true;
        o.ExpressionBodies.UseExpressionProperties = true;
        string result = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.NotNull(root.DescendantNodes().OfType<MethodDeclarationSyntax>().First().Body);
        Assert.NotNull(root.DescendantNodes().OfType<PropertyDeclarationSyntax>().First().AccessorList);
        Assert.Contains("/*keep*/", result);
    }

    [Fact]
    public void ConvertsVoidAndThrowMethodsAndLocalFunctionsWithoutTouchingAsyncOrComments()
    {
        const string source = "using System; using System.Threading.Tasks; class C { int x; void M() => x++; int N() => throw new InvalidOperationException(); async Task A() => await Task.Delay(1); void F() { void Local() => M(); int Fail() => throw new InvalidOperationException(); void Keep() => /* keep */ M(); } }";
        FormatOptions options = new();
        options.ExpressionBodies.UseBlockMethods = true;
        options.ExpressionBodies.UseBlockLocalFunctions = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Empty(root.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error));
        var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
        Assert.IsType<ExpressionStatementSyntax>(methods[0].Body!.Statements.Single());
        Assert.IsType<ThrowStatementSyntax>(methods[1].Body!.Statements.Single());
        Assert.NotNull(methods[2].ExpressionBody);
        var locals = root.DescendantNodes().OfType<LocalFunctionStatementSyntax>().ToArray();
        Assert.IsType<ExpressionStatementSyntax>(locals[0].Body!.Statements.Single());
        Assert.IsType<ThrowStatementSyntax>(locals[1].Body!.Statements.Single());
        Assert.NotNull(locals[2].ExpressionBody);
        Assert.Contains("/* keep */", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void ConvertsConstructorAndOperatorsThrowBodiesAndConditionalCalls()
    {
        const string source = "using System; class C { C() => throw new InvalidOperationException(); static C operator +(C a, C b) => throw new InvalidOperationException(); public static explicit operator int(C a) => throw new InvalidOperationException(); void M(Action a) => a?.Invoke(); }";
        FormatOptions options = new();
        options.ExpressionBodies.UseBlockConstructors = true;
        options.ExpressionBodies.UseBlockOperators = true;
        options.ExpressionBodies.UseBlockMethods = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.IsType<ThrowStatementSyntax>(root.DescendantNodes().OfType<ConstructorDeclarationSyntax>().Single().Body!.Statements.Single());
        Assert.IsType<ThrowStatementSyntax>(root.DescendantNodes().OfType<OperatorDeclarationSyntax>().Single().Body!.Statements.Single());
        Assert.IsType<ThrowStatementSyntax>(root.DescendantNodes().OfType<ConversionOperatorDeclarationSyntax>().Single().Body!.Statements.Single());
        Assert.IsType<ExpressionStatementSyntax>(root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single().Body!.Statements.Single());
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void LambdaConversionRequiresExplicitDelegateTargetAndSkipsExpressionTrees()
    {
        const string source = "using System; using System.Linq.Expressions; class C { Func<int,int> f = x => { return x + 1; }; Expression<Func<int,int>> e = x => { return x + 1; }; }";
        FormatOptions o = new();
        o.ExpressionBodies.UseExpressionLambdas = true;
        string result = CodeFormatter.Reformat(source, o);
        var lambdas = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<SimpleLambdaExpressionSyntax>().ToArray();
        Assert.NotNull(lambdas[0].ExpressionBody);
        Assert.NotNull(lambdas[1].Block);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void SimplifiesOnlyImplicitBackingFieldGetters()
    {
        const string source = "class C { int value; int P { get { return field; } set { field = value + 1; } } int Q { get { return value; } set { this.value = value; } } }";
        FormatOptions o = new();
        o.ExpressionBodies.PreferSimplePropertyAccessors = true;
        string result = CodeFormatter.Reformat(source, o);
        var properties = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<PropertyDeclarationSyntax>().ToArray();
        Assert.Null(properties[0].AccessorList!.Accessors[0].Body);
        Assert.NotNull(properties[1].AccessorList!.Accessors[0].Body);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void OptionsAreOptInAndReadFromToml()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.False(defaults.Format.ExpressionBodies.UseBlockMethods);
        var config = ConfigurationToml.Deserialize("[format.expression_bodies]\nuse_block_methods = true\nprefer_simple_property_accessors = true");
        Assert.True(config.Format.ExpressionBodies.UseBlockMethods);
        Assert.True(config.Format.ExpressionBodies.PreferSimplePropertyAccessors);
    }
}
