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
        Assert.Contains("\n  void M", text);
        Assert.Contains("\n    int x", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void IndentationOptions_ReindentsUsingConfiguredTabStopsAndPreservesLiteralContents()
    {
        const string source = "class C { void M() { string s = \\\"a    b\\\"; } }";
        FormatOptions o = new(); o.Whitespace.IndentStyle = IndentationMode.Tabs; o.Whitespace.IndentSize = 2; o.Whitespace.TabWidth = 2;
        string text = CodeFormatter.Reformat(source.Replace("\\\"", "\""), o);
        Assert.Contains("\n\tvoid M", text);
        Assert.Contains("\n\t\tstring s", text);
        Assert.Contains("\"a    b\"", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Theory]
    [InlineData("#if DEBUG\nclass C {}\n#endif")]
    [InlineData("class C { /* multi\nline */ int x; }")]
    [InlineData("class C { string s = @\"multi\nline\"; }")]
    public void IndentationOptions_FailsClearlyRatherThanReindentingUnsupportedTriviaOrTokens(string source)
    {
        FormatOptions o = new(); o.Whitespace.IndentSize = 2;
        Assert.Throws<InvalidOperationException>(() => CodeFormatter.Reformat(source, o));
    }

    [Fact]
    public void IndentationOptions_ValidatesBoundsAndReadsConfig()
    {
        var config = ConfigurationToml.Deserialize("[format.whitespace]\nindent_size = 2\ntab_width = 8\nindent_style = 'tabs'");
        Assert.Equal(2, config.Format.Whitespace.IndentSize);
        Assert.Equal(8, config.Format.Whitespace.TabWidth);
        Assert.Equal(IndentationMode.Tabs, config.Format.Whitespace.IndentStyle);
        config.Format.Whitespace.TabWidth = 0;
        Assert.Throws<InvalidDataException>(() => CodeFormatter.Reformat("class C {}", config.Format));
    }
}
