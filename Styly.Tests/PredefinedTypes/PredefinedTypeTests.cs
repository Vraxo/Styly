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
        result.Should().Contain("int field");
        result.Should().Contain("string M(int n)");
        result.Should().Contain("int x");
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void PredefinedType_RewritesStaticMemberAccessButNotNameof()
    {
        const string source = "class C { int M() => System.Int32.Parse(\"1\"); string N() => nameof(System.Int32.MaxValue); }";
        FormatOptions options = new();
        options.PredefinedTypes.PreferKeywordsInMemberAccess = true;
        string result = CodeFormatter.Reformat(source, options);
        result.Should().Contain("int.Parse");
        result.Should().Contain("nameof(System.Int32.MaxValue)");
    }

    [Fact]
    public void PredefinedType_LeavesNullableDeclarationsAndCommentsUntouched()
    {
        const string source = "class C { System.Int32? maybe; System./*keep*/Int32 value; }";
        FormatOptions options = new();
        options.PredefinedTypes.PreferKeywordsInDeclarations = true;
        string result = CodeFormatter.Reformat(source, options);
        result.Should().Contain("System.Int32?");
        result.Should().Contain("/*keep*/");
    }

    [Fact]
    public void PredefinedType_SettingsAreOptInAndConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.PredefinedTypes.PreferKeywordsInDeclarations.Should().BeFalse();
        defaults.Format.PredefinedTypes.PreferKeywordsInMemberAccess.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.predefined_types]\nprefer_keywords_in_declarations = true\nprefer_keywords_in_member_access = true");
        config.Format.PredefinedTypes.PreferKeywordsInDeclarations.Should().BeTrue();
        config.Format.PredefinedTypes.PreferKeywordsInMemberAccess.Should().BeTrue();
    }
}
