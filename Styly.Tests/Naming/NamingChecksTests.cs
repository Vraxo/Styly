using Microsoft.CodeAnalysis.CSharp;
using Styly.Cli;
using Styly.Naming;

namespace Styly.Tests.Naming;

public class NamingChecksTests
{
    [Fact]
    public void NamingChecks_ChecksPrefixAndPascalCaseWithSourceLocations()
    {
        const string source = "interface dog { void talk(); }\nclass Bad_name { public int value { get; } public event System.Action wrongEvent; }";
        var options = new NamingOptions
        {
            CheckInterfacePrefix = true,
            CheckTypesPascalCase = true,
            CheckMembersPascalCase = true
        };
        var findings = NamingChecks.Analyze(CSharpSyntaxTree.ParseText(source).GetRoot(), options);
        findings.Should().Contain(f => f.Name == "dog" && f.Message.Contains("start with") && f.Line == 1);
        findings.Should().Contain(f => f.Name == "dog" && f.Message.Contains("PascalCase"));
        findings.Should().Contain(f => f.Name == "talk");
        findings.Should().Contain(f => f.Name == "Bad_name");
        findings.Should().Contain(f => f.Name == "value");
        findings.Should().Contain(f => f.Name == "wrongEvent");
        findings.Count.Should().Be(6);
    }

    [Fact]
    public void NamingChecks_DefaultsDoNotReportAndDoNotModifySource()
    {
        const string source = "interface dog { void talk(); }";
        var root = CSharpSyntaxTree.ParseText(source).GetRoot();
        NamingChecks.Analyze(root, new NamingOptions()).Should().BeEmpty();
        root.ToFullString().Should().Be(source);
    }

    [Fact]
    public void NamingChecks_SupportsCustomPrefixAndVerbatimIdentifiers()
    {
        var options = new NamingOptions { CheckInterfacePrefix = true, InterfacePrefix = "IX", CheckTypesPascalCase = true };
        var root = CSharpSyntaxTree.ParseText("interface @IXWidget {} interface IWidget {} ").GetRoot();
        var finding = NamingChecks.Analyze(root, options).Should().ContainSingle().Which;
        finding.Name.Should().Be("IWidget");
    }

    [Fact]
    public void NamingChecks_RejectsEmptyPrefixWhenEnabled()
    {
        var options = new NamingOptions { CheckInterfacePrefix = true, InterfacePrefix = "" };
        ((Action)(() => NamingChecks.Analyze(CSharpSyntaxTree.ParseText("class C {}").GetRoot(), options))).Should().ThrowExactly<InvalidDataException>();
    }

    [Fact]
    public void NamingChecks_OptionsRoundTripFromToml()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Naming.CheckTypesPascalCase.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[naming]\ncheck_interface_prefix = true\ninterface_prefix = 'IX'\ncheck_types_pascal_case = true\ncheck_members_pascal_case = true");
        config.Naming.CheckInterfacePrefix.Should().BeTrue();
        config.Naming.InterfacePrefix.Should().Be("IX");
        config.Naming.CheckTypesPascalCase.Should().BeTrue();
        config.Naming.CheckMembersPascalCase.Should().BeTrue();
    }
}
