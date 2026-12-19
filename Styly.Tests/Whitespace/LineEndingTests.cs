using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;
using Styly.Whitespace;

namespace Styly.Tests.Whitespace;

public class LineEndingTests
{
    [Theory]
    [InlineData(LineEndingStyle.Lf, "\n")]
    [InlineData(LineEndingStyle.Crlf, "\r\n")]
    public void LineEnding_NormalizesTriviaWithoutChangingVerbatimStringValue(LineEndingStyle style, string newline)
    {
        const string source = "class C\r\n{\n    string S = @\"one\r\ntwo\";\n    int X;\r\n}";
        string originalValue = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<LiteralExpressionSyntax>().Single().Token.ValueText;
        FormatOptions options = new();
        options.RawStrings.PreferRawForMultiline = false;
        options.Whitespace.LineEndings = style;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        var endings = root.DescendantTrivia(descendIntoTrivia: true).Where(t => t.IsKind(SyntaxKind.EndOfLineTrivia)).ToArray();
        endings.Should().NotBeEmpty();
        endings.Should().AllSatisfy(trivia => trivia.ToFullString().Should().Be(newline));
        root.DescendantNodes().OfType<LiteralExpressionSyntax>().Single().Token.ValueText.Should().Be(originalValue);
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void LineEnding_ConfigIsNamedAndDefaultIsBackwardCompatible()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.Whitespace.LineEndings.Should().Be(LineEndingStyle.FormatterDefault);
        var config = ConfigurationToml.Deserialize("[format.whitespace]\nline_endings = 'crlf'");
        config.Format.Whitespace.LineEndings.Should().Be(LineEndingStyle.Crlf);
    }
}
