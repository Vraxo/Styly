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
        Assert.Contains("ArgumentMetadata(\n    string Name,\n    string Description,\n    bool IsOptional)", result);
        Assert.Equal(result, Format(result, RecordParameterStyle.Preserve));
    }

    [Fact]
    public void RecordParameter_PreserveLeavesSingleLineRecordsSingleLine()
    {
        Assert.Contains(SingleLine, Format(SingleLine, RecordParameterStyle.Preserve));
    }

    [Fact]
    public void RecordParameter_SingleLineFlattensRecordParameters()
    {
        Assert.Contains(SingleLine, Format(Multiline, RecordParameterStyle.SingleLine));
    }

    [Fact]
    public void RecordParameter_MultiLineExpandsAndIsIdempotent()
    {
        string result = Format(SingleLine, RecordParameterStyle.MultiLine);
        Assert.Contains("ArgumentMetadata(\n    string Name,\n    string Description,\n    bool IsOptional)", result);
        Assert.Equal(result, Format(result, RecordParameterStyle.MultiLine));
    }

    [Fact]
    public void RecordParameter_NestedRecordUsesContainingIndent()
    {
        string result = Format("class Container { record R(int X, int Y); }", RecordParameterStyle.MultiLine);
        Assert.Contains("record R(\n        int X,\n        int Y)", result);
    }

    [Fact]
    public void RecordParameter_DoesNotApplyToMethodsOrEmptyRecords()
    {
        string result = Format("record Empty(); class C { void M(int x, int y) { } }", RecordParameterStyle.MultiLine);
        Assert.Contains("record Empty()", result);
        Assert.Contains("M(int x, int y)", result);
    }

    [Fact]
    public void RecordParameter_DoesNotMoveCommentsOrIntroduceParseErrors()
    {
        string result = Format("record R(\n    int X, // explanation\n    int Y);", RecordParameterStyle.SingleLine);
        Assert.Contains("// explanation", result);
        Assert.DoesNotContain(CSharpSyntaxTree.ParseText(result).GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
    }

    private static string Format(string source, RecordParameterStyle style)
    {
        FormatOptions options = new();
        options.RecordParameters.Style = style;
        return CodeFormatter.Reformat(source, options).Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
