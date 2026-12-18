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
        Assert.Contains(findings, f => f.Name == "dog" && f.Message.Contains("start with") && f.Line == 1);
        Assert.Contains(findings, f => f.Name == "dog" && f.Message.Contains("PascalCase"));
        Assert.Contains(findings, f => f.Name == "talk");
        Assert.Contains(findings, f => f.Name == "Bad_name");
        Assert.Contains(findings, f => f.Name == "value");
        Assert.Contains(findings, f => f.Name == "wrongEvent");
        Assert.Equal(6, findings.Count);
    }

    [Fact]
    public void NamingChecks_DefaultsDoNotReportAndDoNotModifySource()
    {
        const string source = "interface dog { void talk(); }";
        var root = CSharpSyntaxTree.ParseText(source).GetRoot();
        Assert.Empty(NamingChecks.Analyze(root, new NamingOptions()));
        Assert.Equal(source, root.ToFullString());
    }

    [Fact]
    public void NamingChecks_SupportsCustomPrefixAndVerbatimIdentifiers()
    {
        var options = new NamingOptions { CheckInterfacePrefix = true, InterfacePrefix = "IX", CheckTypesPascalCase = true };
        var root = CSharpSyntaxTree.ParseText("interface @IXWidget {} interface IWidget {} ").GetRoot();
        var finding = Assert.Single(NamingChecks.Analyze(root, options));
        Assert.Equal("IWidget", finding.Name);
    }

    [Fact]
    public void NamingChecks_RejectsEmptyPrefixWhenEnabled()
    {
        var options = new NamingOptions { CheckInterfacePrefix = true, InterfacePrefix = "" };
        Assert.Throws<InvalidDataException>(() => NamingChecks.Analyze(CSharpSyntaxTree.ParseText("class C {}").GetRoot(), options));
    }

    [Fact]
    public void NamingChecks_OptionsRoundTripFromToml()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        Assert.False(defaults.Naming.CheckTypesPascalCase);
        var config = ConfigurationToml.Deserialize("[naming]\ncheck_interface_prefix = true\ninterface_prefix = 'IX'\ncheck_types_pascal_case = true\ncheck_members_pascal_case = true");
        Assert.True(config.Naming.CheckInterfacePrefix);
        Assert.Equal("IX", config.Naming.InterfacePrefix);
        Assert.True(config.Naming.CheckTypesPascalCase);
        Assert.True(config.Naming.CheckMembersPascalCase);
    }
}
