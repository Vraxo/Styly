using Styly.Cli;
using Styly.Core;
using Styly.Whitespace;

namespace Styly.Tests.Whitespace;

public class IndentationOptionsTests
{
    [Fact]
    public void IndentationOptions_ReindentsUsingConfiguredSpacesAndIsIdempotent()
    {
        const string source = "class C { void M() { int x = 1; if (x > 0) { x++; } } }";
        FormatOptions o = new(); o.Whitespace.IndentSize = 2;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("\n  void M");
        text.Should().Contain("\n    int x");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void IndentationOptions_ReindentsUsingConfiguredTabStopsAndPreservesLiteralContents()
    {
        const string source = "class C { void M() { string s = \\\"a    b\\\"; } }";
        FormatOptions o = new(); o.Whitespace.IndentStyle = IndentationMode.Tabs; o.Whitespace.IndentSize = 2; o.Whitespace.TabWidth = 2;
        string text = CodeFormatter.Reformat(source.Replace("\\\"", "\""), o);
        text.Should().Contain("\n\tvoid M");
        text.Should().Contain("\n\t\tstring s");
        text.Should().Contain("\"a    b\"");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Theory]
    [InlineData("#if DEBUG\nclass C {}\n#endif")]
    [InlineData("class C { /* multi\nline */ int x; }")]
    [InlineData("class C { string s = @\"multi\nline\"; }")]
    public void IndentationOptions_FailsClearlyRatherThanReindentingUnsupportedTriviaOrTokens(string source)
    {
        FormatOptions o = new(); o.Whitespace.IndentSize = 2;
        ((Action)(() => CodeFormatter.Reformat(source, o))).Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void IndentationOptions_ValidatesBoundsAndReadsConfig()
    {
        var config = ConfigurationToml.Deserialize("[format.whitespace]\nindent_size = 2\ntab_width = 8\nindent_style = 'tabs'");
        config.Format.Whitespace.IndentSize.Should().Be(2);
        config.Format.Whitespace.TabWidth.Should().Be(8);
        config.Format.Whitespace.IndentStyle.Should().Be(IndentationMode.Tabs);
        config.Format.Whitespace.TabWidth = 0;
        ((Action)(() => CodeFormatter.Reformat("class C {}", config.Format))).Should().ThrowExactly<InvalidDataException>();
    }
}
