using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Qualification;

public class ThisQualificationTests
{
    [Fact]
    public void ThisQualification_RemovesOnlyEnabledQualificationWhenBindingIsUnchanged()
    {
        const string source = "class C { int f; int P { get; set; } void N() {} int M() { this.N(); return this.f + this.P; } }";
        FormatOptions options = new();
        options.Qualification.OmitThisForFields = true;
        options.Qualification.OmitThisForMethods = true;
        string result = CodeFormatter.Reformat(source, options);
        Assert.DoesNotContain("this.f", result);
        Assert.DoesNotContain("this.N", result);
        Assert.Contains("this.P", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, options));
    }

    [Fact]
    public void ThisQualification_KeepsQualificationWhenLocalOrParameterWouldShadowMember()
    {
        const string source = "class C { int f; int M(int f) { return this.f + f; } }";
        FormatOptions options = new();
        options.Qualification.OmitThisForFields = true;
        string result = CodeFormatter.Reformat(source, options);
        Assert.Contains("this.f", result);
    }

    [Fact]
    public void ThisQualification_SkipsCommentsAndIsDisabledByDefault()
    {
        const string source = "class C { int f; int M() => this./*keep*/f; }";
        FormatOptions options = new();
        options.Qualification.OmitThisForFields = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        Assert.Single(root.DescendantNodes().OfType<ThisExpressionSyntax>());
        Assert.Contains("/*keep*/", result);
        Assert.Contains("this.f", CodeFormatter.Reformat("class C { int f; int M() => this.f; }", new()));
    }

    [Fact]
    public void ThisQualification_TomlConfiguresEachMemberKind()
    {
        var config = ConfigurationToml.Deserialize("[format.qualification]\nomit_this_for_fields = true\nomit_this_for_properties = true\nomit_this_for_methods = true\nomit_this_for_events = true");
        Assert.True(config.Format.Qualification.OmitThisForFields);
        Assert.True(config.Format.Qualification.OmitThisForProperties);
        Assert.True(config.Format.Qualification.OmitThisForMethods);
        Assert.True(config.Format.Qualification.OmitThisForEvents);
    }
}
