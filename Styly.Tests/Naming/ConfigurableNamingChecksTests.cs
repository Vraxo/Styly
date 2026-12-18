using Microsoft.CodeAnalysis.CSharp;
using Styly.Cli;
using Styly.Naming;

namespace Styly.Tests.Naming;

public class ConfigurableNamingChecksTests
{
    [Fact]
    public void ConfigurableNamingChecks_RuleScopesCoverKindsAccessibilitiesAndModifiersIndependently()
    {
        const string source = "public interface dog {} internal class cat {} public struct bad_struct {} public enum bad_enum {} class C { private void badMethod() {} protected internal static int badProperty { get; set; } private protected event System.Action badEvent; public int field_name; }";
        NamingOptions o = new();
        o.Interfaces.Severity = NamingSeverity.Suggestion;
        o.Types.Severity = NamingSeverity.Warning;
        o.Members.Severity = NamingSeverity.Error;
        o.Members.IncludePrivate = false;
        o.Members.RequiredModifiers = ["static"];
        var findings = NamingChecks.Analyze(CSharpSyntaxTree.ParseText(source).GetRoot(), o);
        Assert.Contains(findings, f => f.Name == "dog" && f.Severity == NamingSeverity.Suggestion);
        Assert.Contains(findings, f => f.Name == "cat" && f.Severity == NamingSeverity.Warning);
        Assert.Contains(findings, f => f.Name == "bad_struct");
        Assert.Contains(findings, f => f.Name == "bad_enum");
        Assert.Contains(findings, f => f.Name == "badProperty" && f.Severity == NamingSeverity.Error);
        Assert.DoesNotContain(findings, f => f.Name == "badMethod" || f.Name == "badEvent" || f.Name == "field_name");
    }

    [Fact]
    public void ConfigurableNamingChecks_RequiredPrefixSuffixSeparatorAndCapitalizationAreConfigurable()
    {
        NamingOptions o = new();
        o.Interfaces.Severity = NamingSeverity.Warning;
        o.Interfaces.RequiredPrefix = "I";
        o.Interfaces.RequiredSuffix = "Api";
        o.Interfaces.WordSeparator = "_";
        o.Interfaces.Capitalization = NamingCapitalization.PascalCase;
        var root = CSharpSyntaxTree.ParseText("interface IFoo_BarApi {} interface IFoo_barApi {} interface Foo_BarApi {} interface IFoo_Bar {} ").GetRoot();
        var findings = NamingChecks.Analyze(root, o);
        Assert.Equal(3, findings.Count);
        Assert.DoesNotContain(findings, f => f.Name == "IFoo_BarApi");
    }

    [Fact]
    public void ConfigurableNamingChecks_ImplicitAccessibilityAndOffSeverityAreRespected()
    {
        NamingOptions o = new();
        o.Types.Severity = NamingSeverity.Suggestion;
        o.Types.IncludePrivate = false;
        o.Types.IncludePublic = false;
        var root = CSharpSyntaxTree.ParseText("class outer { class inner {} public class publicInner {} } interface iface { class nested {} }").GetRoot();
        var findings = NamingChecks.Analyze(root, o);
        Assert.Contains(findings, f => f.Name == "outer");
        Assert.DoesNotContain(findings, f => f.Name is "inner" or "publicInner" or "nested");
        o.Types.Severity = NamingSeverity.Off;
        Assert.Empty(NamingChecks.Analyze(root, o));
    }

    [Fact]
    public void ConfigurableNamingChecks_RulesRoundTripThroughTomlAndDefaultOff()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.Equal(NamingSeverity.Off, defaults.Naming.Types.Severity);
        var config = ConfigurationToml.Deserialize("[naming.interfaces]\nseverity = 'suggestion'\nrequired_prefix = 'IX'\nrequired_suffix = 'Api'\nword_separator = '_'\ncapitalization = 'camel_case'\ninclude_internal = false\nrequired_modifiers = ['static']");
        Assert.Equal(NamingSeverity.Suggestion, config.Naming.Interfaces.Severity);
        Assert.True(config.Naming.Interfaces.IncludeInterfaces);
        Assert.True(config.Naming.Interfaces.IncludePublic);
        Assert.True(config.Naming.Types.IncludeClasses);
        Assert.Equal(NamingCapitalization.CamelCase, config.Naming.Interfaces.Capitalization);
        Assert.Equal("IX", config.Naming.Interfaces.RequiredPrefix);
        Assert.Equal("Api", config.Naming.Interfaces.RequiredSuffix);
        Assert.Equal("_", config.Naming.Interfaces.WordSeparator);
        Assert.False(config.Naming.Interfaces.IncludeInternal);
        Assert.Equal(new[] { "static" }, config.Naming.Interfaces.RequiredModifiers);
    }
}
