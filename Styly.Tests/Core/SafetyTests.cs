using Styly.Core;

namespace Styly.Tests.Core;

public class SafetyTests : FormatterTestBase
{
    [Fact]
    public void Safety_ThrowsOnSyntaxErrors()
    {
        string input = "public class C { int x = ; }"; // Syntax error

        ((Action)(() => CodeFormatter.Reformat(input, new FormatOptions()))).Should().ThrowExactly<InvalidOperationException>();
    }
}