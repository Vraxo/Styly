using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.PredefinedTypes;

public class PredefinedTypeTests
{
    [Fact]
    public void PredefinedType_RewritesResolvedDeclarationTypesWhenEnabled()
    {
        const string source = "class C { System.Int32 field; System.String M(System.Int32 n) { System.Int32 x = n; return null; } }";
        FormatOptions options = new();
        options.PredefinedTypes.PreferKeywordsInDeclarations = true;
        string result = CodeFormatter.Reformat(source, options);
        Assert.Contains("int field", result);
        Assert.Contains("string M(int n)", result);
        Assert.Contains("int x", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void PredefinedType_RewritesStaticMemberAccessButNotNameof()
    {
        const string source = "class C { int M() => System.Int32.Parse(\"1\"); string N() => nameof(System.Int32.MaxValue); }";
        FormatOptions options = new();
        options.PredefinedTypes.PreferKeywordsInMemberAccess = true;
        string result = CodeFormatter.Reformat(source, options);
        Assert.Contains("int.Parse", result);
        Assert.Contains("nameof(System.Int32.MaxValue)", result);
    }

    [Fact]
    public void PredefinedType_LeavesNullableDeclarationsAndCommentsUntouched()
    {
        const string source = "class C { System.Int32? maybe; System./*keep*/Int32 value; }";
        FormatOptions options = new();
        options.PredefinedTypes.PreferKeywordsInDeclarations = true;
        string result = CodeFormatter.Reformat(source, options);
        Assert.Contains("System.Int32?", result);
        Assert.Contains("/*keep*/", result);
    }

    [Fact]
    public void PredefinedType_SettingsAreOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.False(defaults.Format.PredefinedTypes.PreferKeywordsInDeclarations);
        Assert.False(defaults.Format.PredefinedTypes.PreferKeywordsInMemberAccess);
        var config = ConfigurationToml.Deserialize("[format.predefined_types]\nprefer_keywords_in_declarations = true\nprefer_keywords_in_member_access = true");
        Assert.True(config.Format.PredefinedTypes.PreferKeywordsInDeclarations);
        Assert.True(config.Format.PredefinedTypes.PreferKeywordsInMemberAccess);
    }
}
