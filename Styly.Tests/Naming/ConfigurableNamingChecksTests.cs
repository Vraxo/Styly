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
        findings.Should().Contain(f => f.Name == "dog" && f.Severity == NamingSeverity.Suggestion);
        findings.Should().Contain(f => f.Name == "cat" && f.Severity == NamingSeverity.Warning);
        findings.Should().Contain(f => f.Name == "bad_struct");
        findings.Should().Contain(f => f.Name == "bad_enum");
        findings.Should().Contain(f => f.Name == "badProperty" && f.Severity == NamingSeverity.Error);
        findings.Should().NotContain(f => f.Name == "badMethod" || f.Name == "badEvent" || f.Name == "field_name");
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
        findings.Count.Should().Be(3);
        findings.Should().NotContain(f => f.Name == "IFoo_BarApi");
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
        findings.Should().Contain(f => f.Name == "outer");
        findings.Should().NotContain(f => f.Name == "inner" || f.Name == "publicInner" || f.Name == "nested");
        o.Types.Severity = NamingSeverity.Off;
        NamingChecks.Analyze(root, o).Should().BeEmpty();
    }

    [Fact]
    public void ConfigurableNamingChecks_RulesRoundTripThroughTomlAndDefaultOff()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Naming.Types.Severity.Should().Be(NamingSeverity.Off);
        var config = ConfigurationToml.Deserialize("[naming.interfaces]\nseverity = 'suggestion'\nrequired_prefix = 'IX'\nrequired_suffix = 'Api'\nword_separator = '_'\ncapitalization = 'camel_case'\ninclude_internal = false\nrequired_modifiers = ['static']");
        config.Naming.Interfaces.Severity.Should().Be(NamingSeverity.Suggestion);
        config.Naming.Interfaces.IncludeInterfaces.Should().BeTrue();
        config.Naming.Interfaces.IncludePublic.Should().BeTrue();
        config.Naming.Types.IncludeClasses.Should().BeTrue();
        config.Naming.Interfaces.Capitalization.Should().Be(NamingCapitalization.CamelCase);
        config.Naming.Interfaces.RequiredPrefix.Should().Be("IX");
        config.Naming.Interfaces.RequiredSuffix.Should().Be("Api");
        config.Naming.Interfaces.WordSeparator.Should().Be("_");
        config.Naming.Interfaces.IncludeInternal.Should().BeFalse();
        config.Naming.Interfaces.RequiredModifiers.Should().Equal(new[] { "static" });
    }
}
