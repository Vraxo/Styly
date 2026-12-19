using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Styly.Core;
using Styly.RecordParameters;

namespace Styly.Tests.RecordParameters;

public class RecordParameterTests
{
    private const string Multiline = "internal sealed record ArgumentMetadata(\n    string Name,\n    string Description,\n    bool IsOptional);";
    private const string SingleLine = "internal sealed record ArgumentMetadata(string Name, string Description, bool IsOptional);";

    [Fact]
    public void RecordParameter_DefaultPreservesMultilineRecordParameters()
    {
        string result = Format(Multiline, RecordParameterStyle.Preserve);
        result.Should().Contain("ArgumentMetadata(\n    string Name,\n    string Description,\n    bool IsOptional)");
        Format(result, RecordParameterStyle.Preserve).Should().Be(result);
    }

    [Fact]
    public void RecordParameter_PreserveLeavesSingleLineRecordsSingleLine()
    {
        Format(SingleLine, RecordParameterStyle.Preserve).Should().Contain(SingleLine);
    }

    [Fact]
    public void RecordParameter_SingleLineFlattensRecordParameters()
    {
        Format(Multiline, RecordParameterStyle.SingleLine).Should().Contain(SingleLine);
    }

    [Fact]
    public void RecordParameter_MultiLineExpandsAndIsIdempotent()
    {
        string result = Format(SingleLine, RecordParameterStyle.MultiLine);
        result.Should().Contain("ArgumentMetadata(\n    string Name,\n    string Description,\n    bool IsOptional)");
        Format(result, RecordParameterStyle.MultiLine).Should().Be(result);
    }

    [Fact]
    public void RecordParameter_NestedRecordUsesContainingIndent()
    {
        string result = Format("class Container { record R(int X, int Y); }", RecordParameterStyle.MultiLine);
        result.Should().Contain("record R(\n        int X,\n        int Y)");
    }

    [Fact]
    public void RecordParameter_DoesNotApplyToMethodsOrEmptyRecords()
    {
        string result = Format("record Empty(); class C { void M(int x, int y) { } }", RecordParameterStyle.MultiLine);
        result.Should().Contain("record Empty()");
        result.Should().Contain("M(int x, int y)");
    }

    [Fact]
    public void RecordParameter_DoesNotMoveCommentsOrIntroduceParseErrors()
    {
        string result = Format("record R(\n    int X, // explanation\n    int Y);", RecordParameterStyle.SingleLine);
        result.Should().Contain("// explanation");
        CSharpSyntaxTree.ParseText(result).GetDiagnostics().Should().NotContain(d => d.Severity == DiagnosticSeverity.Error);
    }

    private static string Format(string source, RecordParameterStyle style)
    {
        FormatOptions options = new();
        options.RecordParameters.Style = style;
        return CodeFormatter.Reformat(source, options).Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
