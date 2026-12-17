using Styly.Core;
using Styly.Tests.Core;
using Styly.Initializer;

namespace Styly.Tests.Initializer;

public class InitializerCollectionTests : FormatterTestBase
{
    [Fact]
    public static void Initializers_Collection_MultiLine()
    {
        string input = "var l = new List<int> { 1, 2, 3 };";

        string expected = """
            var l = new List<int>
            {
                1,
                2,
                3
            };
            """;

        FormatOptions options = new();
        options.Initializers.Collection = InitializerStyle.MultiLine;
        AssertFormatting(input, expected, options);
    }

    [Fact]
    public static void Initializers_CollectionExpression_MultiLine()
    {
        string input = "var x = [1, 2];";

        string expected = """
            var x =
            [
                1,
                2
            ];
            """;

        FormatOptions options = new();
        options.Initializers.Collection = InitializerStyle.MultiLine;
        AssertFormatting(input, expected, options);
    }
    [Theory]
    [InlineData("class C { int[,] a = new int[,] { { 1, 2 }, { 3, 4 } }; }")]
    [InlineData("class C { int[][] a = new int[][] { new int[] { 1 }, new int[] { 2 } }; }")]
    [InlineData("class C { int[,] a = new int[,] {\n { 1, 2 },\n { 3, 4 }\n }; }")]
    public static void NestedArrayInitializersAreIdempotent(string input)
    {
        FormatOptions options = new();
        string once = CodeFormatter.Reformat(input, options);
        Assert.Equal(once, CodeFormatter.Reformat(once, options));
    }
}