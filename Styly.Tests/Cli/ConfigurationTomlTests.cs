using Styly.Cli;

namespace Styly.Tests.Cli;

public class ConfigurationTomlTests
{
    [Fact]
    public void ConfigurationToml_DiagnosticGroupsSupportLegacyAndRejectConflicts()
    {
        string defaults = ConfigurationToml.SerializeDefault();
        Assert.Contains("[diagnostics.nullability]", defaults);
        Assert.Contains("[diagnostics.testing]", defaults);
        var grouped = ConfigurationToml.Deserialize("[diagnostics.testing]\nuse_test_cancellation_token = 'off'\n[diagnostics.nullability]\ndereference = 'off'");
        var legacy = ConfigurationToml.Deserialize("[diagnostics]\nuse_test_cancellation_token = 'off'\nnullable_dereference = 'off'");
        Assert.Equal("off", grouped.Diagnostics.Testing.UseTestCancellationToken);
        Assert.Equal(grouped.Diagnostics.Nullability.Dereference, legacy.Diagnostics.Nullability.Dereference);
        Assert.Equal(grouped.Diagnostics.Testing.UseTestCancellationToken, legacy.Diagnostics.Testing.UseTestCancellationToken);
        Assert.Throws<InvalidDataException>(() => ConfigurationToml.Deserialize(
            "[diagnostics]\nnullable_dereference = 'off'\n[diagnostics.nullability]\ndereference = 'check'"));
        Assert.Throws<InvalidDataException>(() => ConfigurationToml.Deserialize("[diagnostics.testing]\nunknown = 'off'"));
        Assert.Throws<InvalidDataException>(() => ConfigurationToml.Deserialize("[diagnostics.unknown]\nthing = 'off'"));
    }

    [Fact]
    public void ConfigurationToml_GeneratedEnumSettingsUseReadableNamesAndRoundTrip()
    {
        string toml = ConfigurationToml.SerializeDefault();
        Assert.Contains("namespace = \"file\"", toml);
        Assert.Contains("sort = \"none\"", toml);
        Assert.Contains("style = \"preserve\"", toml);
        var config = ConfigurationToml.Deserialize(toml);
        Assert.Equal(Styly.Namespace.NamespaceFormat.File, config.Format.Namespace);
        Assert.Equal(Styly.Initializer.InitializerStyle.Preserve, config.Format.Initializers.Object);
    }

    [Theory]
    [InlineData("style = 2")]
    [InlineData("style = 'multi_line'")]
    [InlineData("style = 'MultiLine'")]
    public void ConfigurationToml_AcceptsLegacyNumbersAndEnumNames(string setting)
    {
        var config = ConfigurationToml.Deserialize("[format.record_parameters]\n" + setting);
        Assert.Equal(Styly.RecordParameters.RecordParameterStyle.MultiLine, config.Format.RecordParameters.Style);
    }

    [Theory]
    [InlineData("style = 'multi_lien'")]
    [InlineData("style = 7")]
    [InlineData("style = 4294967296")]
    public void ConfigurationToml_RejectsInvalidEnumValues(string setting)
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            ConfigurationToml.Deserialize("[format.record_parameters]\n" + setting));
        Assert.Contains("format.record_parameters.style", error.Message);
        Assert.Contains("multi_line", error.Message);
    }

    [Fact]
    public void ConfigurationToml_SupportsNullableEnumProperties()
    {
        var config = ConfigurationToml.Deserialize("[format.variables]\nuse_var = 'when_apparent'");
        Assert.Equal(Styly.Variables.UseVarOption.WhenApparent, config.Format.Variables!.UseVar);
    }

    [Fact]
    public void ConfigurationToml_RecordParameterStyleIsConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.Equal(Styly.RecordParameters.RecordParameterStyle.Preserve, defaults.Format.RecordParameters.Style);
        var configured = ConfigurationToml.Deserialize("[format.record_parameters]\nstyle = 'multi_line'");
        Assert.Equal(Styly.RecordParameters.RecordParameterStyle.MultiLine, configured.Format.RecordParameters.Style);
    }

    [Fact]
    public void ConfigurationToml_DiagnosticActionsRoundTripAndHaveExplicitDefaults()
    {
        string toml = ConfigurationToml.SerializeDefault();
        Assert.Contains("use_test_cancellation_token = \"fix\"", toml);
        var defaults = ConfigurationToml.Deserialize(toml);
        Assert.Equal("fix", defaults.Diagnostics.Testing.UseTestCancellationToken);
        Assert.Equal("check", defaults.Diagnostics.Nullability.Dereference);
        var configured = ConfigurationToml.Deserialize("[diagnostics]\nuse_test_cancellation_token = 'off'\nseal_internal_types = 'check'");
        Assert.Equal("off", configured.Diagnostics.Testing.UseTestCancellationToken);
        Assert.Equal("check", configured.Diagnostics.Types.SealInternalTypes);
        Assert.Throws<InvalidDataException>(() => ConfigurationToml.Deserialize("[diagnostics]\nunknown_rule = 'off'"));
    }

    [Fact]
    public void ConfigurationToml_DefaultsUseSnakeCaseAndSeparatedTables()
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
    public void ConfigurationToml_ReadsSnakeCaseAndLegacyCamelCase(string toml)
    {
        var config = ConfigurationToml.Deserialize(toml);
        Assert.True(config.Format.Modifiers.MakeStaticWhenPossible);
        Assert.True(config.Format.JsInterop.GuardUnguardedCalls);
    }

    [Fact]
    public void ConfigurationToml_PreservesUserStringValues()
    {
        var config = ConfigurationToml.Deserialize("include = ['myCamelCase/**/*.cs']\nreferences = ['MyLibrary.dll']");
        Assert.Equal("myCamelCase/**/*.cs", Assert.Single(config.Include));
        Assert.Equal("MyLibrary.dll", Assert.Single(config.References));
    }

    [Fact]
    public void ConfigurationToml_RejectsAmbiguousAliasesInsteadOfSilentlyPickingOne()
    {
        Assert.Throws<InvalidDataException>(() => ConfigurationToml.Deserialize(
            "[format.modifiers]\nmakeStaticWhenPossible = true\nmake_static_when_possible = false"));
    }
}
