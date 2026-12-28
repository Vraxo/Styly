using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Styly.Core;

namespace Styly.Tests.Core;

public class MethodParameterTests
{
    private const string Multiline =
        "public static class C\n{\n    public static Task CopyAsync(\n        this IClipboardService clipboard,\n        IClipboardMonitor clipboardMonitor,\n        string text)\n    {\n    }\n}";

    [Fact]
    public void MethodParameters_MultiLineListsArePreservedAndIdempotent()
    {
        string result = Format(Multiline);
        result.Should().Contain("CopyAsync(\n        this IClipboardService clipboard,\n        IClipboardMonitor clipboardMonitor,\n        string text)");
        Format(result).Should().Be(result);
    }

    [Fact]
    public void MethodParameters_SingleLineListsStaySingleLine()
    {
        Format("class C { void M(int x, int y) { } }").Should().Contain("M(int x, int y)");
    }

    [Fact]
    public void MethodParameters_MultiLineConstructorsArePreserved()
    {
        string result = Format("class C\n{\n    public C(\n        int x,\n        int y)\n    {\n    }\n}");
        result.Should().Contain("C(\n        int x,\n        int y)");
    }

    [Fact]
    public void MethodParameters_CommentsAreNotMoved()
    {
        string result = Format("class C\n{\n    void M(\n        int x, // explanation\n        int y)\n    {\n    }\n}");
        result.Should().Contain("// explanation");
        CSharpSyntaxTree.ParseText(result).GetDiagnostics().Should().NotContain(d => d.Severity == DiagnosticSeverity.Error);
    }

    private static string Format(string source)
    {
        return CodeFormatter.Reformat(source, new FormatOptions()).Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
