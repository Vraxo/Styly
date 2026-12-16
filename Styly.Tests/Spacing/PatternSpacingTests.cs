using Styly.Core;

namespace Styly.Tests.Spacing;

public class PatternSpacingTests
{
    [Fact]
    public async Task PatternAndNullableCastHaveSdkTokenSpacingAndAreIdempotent()
    {
        const string input = "class C { bool M(object o) => Get(o) is not null; object N(object o) => (string?)o; object Get(object o) => o; }";
        var options = new FormatOptions();
        string first = await CodeFormatter.ReformatScriptAsync(input, options);
        string second = await CodeFormatter.ReformatScriptAsync(first, options);
        Assert.Contains("Get(o) is not null", first);
        Assert.Contains("(string?)o", first);
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task PatternAndNullableCastKeepInterveningComments()
    {
        const string input = "class C { bool M(object o) => Get(o) /*keep*/ is not null; object N(object o) => (string? /*keep*/ )o; object Get(object o) => o; }";
        string output = await CodeFormatter.ReformatScriptAsync(input, new FormatOptions());
        Assert.Equal(2, output.Split("/*keep*/").Length - 1);
    }
}
