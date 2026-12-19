using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class BlockStyleTests
{
    [Fact]
    public void BlockStyle_ReplacesOnlySafeIntegerSwaps()
    {
        const string source = "class C { void M(int x, int y) { int temp = x; x = y; y = temp; } void N(int x, int y) { int temp = x; x = y; y = temp; System.Console.WriteLine(temp); } }";
        FormatOptions o = new(); o.Expressions.PreferTupleSwapForIntegers = true;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("(x, y) = (y, x)");
        text.Should().Contain("WriteLine(temp)");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void BlockStyle_InlinesIntegerOutVariableAndSkipsDiscardAndComments()
    {
        const string source = "class C { static bool Try(out int x) { x = 1; return true; } void M() { int x; Try(out x); int _; Try(out _); int y; Try(out /*keep*/ y); } }";
        FormatOptions o = new(); o.Expressions.PreferInlineIntegerOutVariable = true;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("out int x");
        text.Should().Contain("int _;");
        text.Should().Contain("/*keep*/");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void BlockStyle_ConvertsTwoBranchIntegerSwitchToSwitchExpression()
    {
        const string source = "class C { int M(int x) { switch (x) { case 0: return 1; default: return 2; } } }";
        FormatOptions o = new(); o.Expressions.PreferIntegerSwitchExpression = true;
        string text = CodeFormatter.Reformat(source, o);
        CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<SwitchExpressionSyntax>().Should().ContainSingle();
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void BlockStyle_UsesOrPatternOnlyForUncapturedIntegerParameter()
    {
        const string source = "class C { bool M(int x) { return x == 1 || x == 2; } bool N(int x) { System.Func<int> f = () => x; return x == 1 || x == 2; } }";
        FormatOptions o = new(); o.Expressions.PreferIntegerOrPattern = true;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("x is 1 or 2");
        text.Should().Contain("x == 1 || x == 2");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void BlockStyle_ConvertsOnlyExactlyMatchingUnambiguousStaticMethodGroup()
    {
        const string source = "using System; class C { static int F(int x) => x; static int G(int x) => x; static int G(string x) => 0; Func<int,int> f = x => C.F(x); Func<int,int> g = x => C.G(x); }";
        FormatOptions o = new(); o.Expressions.PreferStaticMethodGroup = true;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("f = C.F");
        text.Should().Contain("x => C.G(x)");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void BlockStyle_DoesNotConvertConditionalMethodsToDelegates()
    {
        const string source = "using System; using System.Diagnostics; class C { [Conditional(\"DEBUG\")] public static void M(int x) {} Action<int> f = x => C.M(x); }";
        FormatOptions o = new(); o.Expressions.PreferStaticMethodGroup = true;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("x => C.M(x)");
    }

    [Fact]
    public void BlockStyle_RulesAreOptInAndConfigurable()
    {
        ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Expressions.PreferIntegerSwitchExpression.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_integer_switch_expression = true\nprefer_integer_or_pattern = true\nprefer_static_method_group = true\nprefer_inline_integer_out_variable = true\nprefer_tuple_swap_for_integers = true");
        config.Format.Expressions.PreferTupleSwapForIntegers.Should().BeTrue();
        config.Format.Expressions.PreferStaticMethodGroup.Should().BeTrue();
    }
}
