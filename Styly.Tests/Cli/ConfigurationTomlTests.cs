using Styly.Cli;

namespace Styly.Tests.Cli;

public class ConfigurationTomlTests
{
    [Fact]
    public void DiagnosticActionsRoundTripAndHaveExplicitDefaults()
    {
        string toml = ConfigurationToml.SerializeDefault();
        Assert.Contains("use_test_cancellation_token = \"fix\"", toml);
        var defaults = ConfigurationToml.Deserialize(toml);
        Assert.Equal("fix", defaults.Diagnostics.UseTestCancellationToken);
        Assert.Equal("check", defaults.Diagnostics.NullableDereference);
        var configured = ConfigurationToml.Deserialize("[diagnostics]\nuse_test_cancellation_token = 'off'\nseal_internal_types = 'check'");
        Assert.Equal("off", configured.Diagnostics.UseTestCancellationToken);
        Assert.Equal("check", configured.Diagnostics.SealInternalTypes);
        Assert.Throws<InvalidDataException>(() => ConfigurationToml.Deserialize("[diagnostics]\nunknown_rule = 'off'"));
    }

    [Fact]
    public void DefaultsUseSnakeCaseAndSeparatedTables()
    {
        string toml = ConfigurationToml.SerializeDefault().Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.Contains("\n\n[format]\n", toml);
        Assert.Contains("\n\n[format.js_interop]\n", toml);
        Assert.Contains("make_static_when_possible = false", toml);
        Assert.Contains("empty_line_around_multi_line_expression = true", toml);
        Assert.DoesNotContain("makeStaticWhenPossible", toml);
        Assert.True(ConfigurationToml.Deserialize(toml).Format.Optimization.PreferLengthCountOverAny);
    }

    [Theory]
    [InlineData("[format.modifiers]\nmake_static_when_possible = true\n[format.js_interop]\nguard_unguarded_calls = true")]
    [InlineData("[format.modifiers]\nmakeStaticWhenPossible = true\n[format.jsInterop]\nguardUnguardedCalls = true")]
    public void ReadsSnakeCaseAndLegacyCamelCase(string toml)
    {
        var config = ConfigurationToml.Deserialize(toml);
        Assert.True(config.Format.Modifiers.MakeStaticWhenPossible);
        Assert.True(config.Format.JsInterop.GuardUnguardedCalls);
    }

    [Fact]
    public void PreservesUserStringValues()
    {
        var config = ConfigurationToml.Deserialize("include = ['myCamelCase/**/*.cs']\nreferences = ['MyLibrary.dll']");
        Assert.Equal("myCamelCase/**/*.cs", Assert.Single(config.Include));
        Assert.Equal("MyLibrary.dll", Assert.Single(config.References));
    }

    [Fact]
    public void RejectsAmbiguousAliasesInsteadOfSilentlyPickingOne()
    {
        Assert.Throws<InvalidDataException>(() => ConfigurationToml.Deserialize(
            "[format.modifiers]\nmakeStaticWhenPossible = true\nmake_static_when_possible = false"));
    }
}
