using Styly.Cli;

namespace Styly.Tests.Cli;

public class ConfigurationTomlTests
{
    [Fact]
    public void ConfigurationToml_DiagnosticGroupsSupportLegacyAndRejectConflicts()
    {
        string defaults = ConfigurationToml.SerializeDefault();
        defaults.Should().Contain("[diagnostics.nullability]");
        defaults.Should().Contain("[diagnostics.testing]");
        var grouped = ConfigurationToml.Deserialize("[diagnostics.testing]\nuse_test_cancellation_token = 'off'\n[diagnostics.nullability]\ndereference = 'off'");
        var legacy = ConfigurationToml.Deserialize("[diagnostics]\nuse_test_cancellation_token = 'off'\nnullable_dereference = 'off'");
        grouped.Diagnostics.Testing.UseTestCancellationToken.Should().Be("off");
        legacy.Diagnostics.Nullability.Dereference.Should().Be(grouped.Diagnostics.Nullability.Dereference);
        legacy.Diagnostics.Testing.UseTestCancellationToken.Should().Be(grouped.Diagnostics.Testing.UseTestCancellationToken);
        ((Action)(() => ConfigurationToml.Deserialize(
            "[diagnostics]\nnullable_dereference = 'off'\n[diagnostics.nullability]\ndereference = 'check'"))).Should().ThrowExactly<InvalidDataException>();
        ((Action)(() => ConfigurationToml.Deserialize("[diagnostics.testing]\nunknown = 'off'"))).Should().ThrowExactly<InvalidDataException>();
        ((Action)(() => ConfigurationToml.Deserialize("[diagnostics.unknown]\nthing = 'off'"))).Should().ThrowExactly<InvalidDataException>();
    }

    [Fact]
    public void ConfigurationToml_RejectsUnknownSettingsWithSuggestion()
    {
        var typo = ((Action)(() => ConfigurationToml.Deserialize("[format.usings]\nsrot = 'none'")))
            .Should().ThrowExactly<InvalidDataException>().Which;
        typo.Message.Should().Contain("format.usings.srot");
        typo.Message.Should().Contain("Did you mean 'sort'?");

        ((Action)(() => ConfigurationToml.Deserialize("unknown_top = 1"))).Should().ThrowExactly<InvalidDataException>();
        ((Action)(() => ConfigurationToml.Deserialize("[format.whitespace.preservation]\nnot_a_thing = true")))
            .Should().ThrowExactly<InvalidDataException>();
    }

    [Fact]
    public void ConfigurationJson_LoadsSameSettingsAsToml()
    {
        var fromJson = ConfigurationToml.DeserializeJson(
            /*lang=json,strict*/
                                 """{ "format": { "usings": { "sort": "none" }, "js_interop": { "guard_unguarded_calls": true } }, "include": ["**/*.cs"] }""");
        fromJson.Format.JsInterop.GuardUnguardedCalls.Should().BeTrue();
        fromJson.Include.Should().ContainSingle().Which.Should().Be("**/*.cs");

        var fromToml = ConfigurationToml.Deserialize("include = ['**/*.cs']\n[format.js_interop]\nguard_unguarded_calls = true");
        fromJson.Format.Usings.Sort.Should().Be(fromToml.Format.Usings.Sort);
    }

    [Fact]
    public void ConfigurationJson_RejectsUnknownSettingsWithSuggestion()
    {
        var typo = ((Action)(() => ConfigurationToml.DeserializeJson(/*lang=json,strict*/ """{ "format": { "usings": { "srot": "none" } } }""")))
            .Should().ThrowExactly<InvalidDataException>().Which;
        typo.Message.Should().Contain("format.usings.srot");
        typo.Message.Should().Contain("Did you mean 'sort'?");
    }

    [Fact]
    public void ConfigurationJson_SchemaCarriesDefaultsAndEnumValues()
    {
        var schema = ConfigurationJsonSchema.Create();
        var guard = schema["properties"]!["format"]!["properties"]!["js_interop"]!["properties"]!["guard_unguarded_calls"]!;
        guard["type"]!.GetValue<string>().Should().Be("boolean");
        guard["default"]!.GetValue<bool>().Should().BeFalse();

        var sort = schema["properties"]!["format"]!["properties"]!["usings"]!["properties"]!["sort"]!;
        sort["default"]!.GetValue<string>().Should().Be("none");
        sort["enum"]!.AsArray().Should().Contain(node => node!.GetValue<string>() == "none");
    }

    [Fact]
    public void ConfigurationToml_GeneratedEnumSettingsUseReadableNamesAndRoundTrip()
    {
        string toml = ConfigurationToml.SerializeDefault();
        toml.Should().Contain("namespace = \"file\"");
        toml.Should().Contain("sort = \"none\"");
        toml.Should().Contain("style = \"preserve\"");
        var config = ConfigurationToml.Deserialize(toml);
        config.Format.Namespace.Should().Be(Styly.Namespace.NamespaceFormat.File);
        config.Format.Initializers.Object.Should().Be(Styly.Initializer.InitializerStyle.Preserve);
    }

    [Theory]
    [InlineData("style = 2")]
    [InlineData("style = 'multi_line'")]
    [InlineData("style = 'MultiLine'")]
    public void ConfigurationToml_AcceptsLegacyNumbersAndEnumNames(string setting)
    {
        var config = ConfigurationToml.Deserialize("[format.record_parameters]\n" + setting);
        config.Format.RecordParameters.Style.Should().Be(Styly.RecordParameters.RecordParameterStyle.MultiLine);
    }

    [Theory]
    [InlineData("style = 'multi_lien'")]
    [InlineData("style = 7")]
    [InlineData("style = 4294967296")]
    public void ConfigurationToml_RejectsInvalidEnumValues(string setting)
    {
        var error = ((Action)(() =>
            ConfigurationToml.Deserialize("[format.record_parameters]\n" + setting))).Should().ThrowExactly<InvalidDataException>().Which;
        error.Message.Should().Contain("format.record_parameters.style");
        error.Message.Should().Contain("multi_line");
    }

    [Fact]
    public void ConfigurationToml_SupportsNullableEnumProperties()
    {
        var config = ConfigurationToml.Deserialize("[format.variables]\nuse_var = 'when_apparent'");
        config.Format.Variables!.UseVar.Should().Be(Styly.Variables.UseVarOption.WhenApparent);
    }

    [Fact]
    public void ConfigurationToml_RecordParameterStyleIsConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.RecordParameters.Style.Should().Be(Styly.RecordParameters.RecordParameterStyle.Preserve);
        var configured = ConfigurationToml.Deserialize("[format.record_parameters]\nstyle = 'multi_line'");
        configured.Format.RecordParameters.Style.Should().Be(Styly.RecordParameters.RecordParameterStyle.MultiLine);
    }

    [Fact]
    public void ConfigurationToml_DiagnosticActionsRoundTripAndHaveExplicitDefaults()
    {
        string toml = ConfigurationToml.SerializeDefault();
        toml.Should().Contain("avoid_blocking_task_operations = \"fix\"");
        toml.Should().Contain("use_test_cancellation_token = \"fix\"");
        var defaults = ConfigurationToml.Deserialize(toml);
        defaults.Diagnostics.Testing.AvoidBlockingTaskOperations.Should().Be("fix");
        defaults.Diagnostics.Testing.UseTestCancellationToken.Should().Be("fix");
        defaults.Diagnostics.Nullability.Dereference.Should().Be("check");
        var configured = ConfigurationToml.Deserialize("[diagnostics]\navoid_blocking_task_operations = 'check'\nuse_test_cancellation_token = 'off'\nseal_internal_types = 'check'");
        configured.Diagnostics.Testing.AvoidBlockingTaskOperations.Should().Be("check");
        configured.Diagnostics.Testing.UseTestCancellationToken.Should().Be("off");
        configured.Diagnostics.Types.SealInternalTypes.Should().Be("check");
        ((Action)(() => ConfigurationToml.Deserialize("[diagnostics]\nunknown_rule = 'off'"))).Should().ThrowExactly<InvalidDataException>();
    }

    [Fact]
    public void ConfigurationToml_DefaultsUseSnakeCaseAndSeparatedTables()
    {
        string toml = ConfigurationToml.SerializeDefault().Replace("\r\n", "\n", StringComparison.Ordinal);
        toml.Should().Contain("\n\n[format]\n");
        toml.Should().Contain("\n\n[format.js_interop]\n");
        toml.Should().Contain("make_static_when_possible = false");
        toml.Should().Contain("empty_line_around_multi_line_expression = true");
        toml.Should().NotContain("makeStaticWhenPossible");
        ConfigurationToml.Deserialize(toml).Format.Optimization.PreferLengthCountOverAny.Should().BeTrue();
    }

    [Theory]
    [InlineData("[format.modifiers]\nmake_static_when_possible = true\n[format.js_interop]\nguard_unguarded_calls = true")]
    [InlineData("[format.modifiers]\nmakeStaticWhenPossible = true\n[format.jsInterop]\nguardUnguardedCalls = true")]
    public void ConfigurationToml_ReadsSnakeCaseAndLegacyCamelCase(string toml)
    {
        var config = ConfigurationToml.Deserialize(toml);
        config.Format.Modifiers.MakeStaticWhenPossible.Should().BeTrue();
        config.Format.JsInterop.GuardUnguardedCalls.Should().BeTrue();
    }

    [Fact]
    public void ConfigurationToml_PreservesUserStringValues()
    {
        var config = ConfigurationToml.Deserialize("include = ['myCamelCase/**/*.cs']\nreferences = ['MyLibrary.dll']");
        config.Include.Should().ContainSingle().Which.Should().Be("myCamelCase/**/*.cs");
        config.References.Should().ContainSingle().Which.Should().Be("MyLibrary.dll");
    }

    [Fact]
    public void ConfigurationToml_RejectsAmbiguousAliasesInsteadOfSilentlyPickingOne()
    {
        ((Action)(() => ConfigurationToml.Deserialize(
            "[format.modifiers]\nmakeStaticWhenPossible = true\nmake_static_when_possible = false"))).Should().ThrowExactly<InvalidDataException>();
    }
}
