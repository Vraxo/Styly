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
        result.Should().NotContain("this.f");
        result.Should().NotContain("this.N");
        result.Should().Contain("this.P");
        CodeFormatter.Reformat(result, options).Should().Be(result);
    }

    [Fact]
    public void ThisQualification_KeepsQualificationWhenLocalOrParameterWouldShadowMember()
    {
        const string source = "class C { int f; int M(int f) { return this.f + f; } }";
        FormatOptions options = new();
        options.Qualification.OmitThisForFields = true;
        string result = CodeFormatter.Reformat(source, options);
        result.Should().Contain("this.f");
    }

    [Fact]
    public void ThisQualification_SkipsCommentsAndIsDisabledByDefault()
    {
        const string source = "class C { int f; int M() => this./*keep*/f; }";
        FormatOptions options = new();
        options.Qualification.OmitThisForFields = true;
        string result = CodeFormatter.Reformat(source, options);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        root.DescendantNodes().OfType<ThisExpressionSyntax>().Should().ContainSingle();
        result.Should().Contain("/*keep*/");
        CodeFormatter.Reformat("class C { int f; int M() => this.f; }", new()).Should().Contain("this.f");
    }

    [Fact]
    public void ThisQualification_TomlConfiguresEachMemberKind()
    {
        var config = ConfigurationToml.Deserialize("[format.qualification]\nomit_this_for_fields = true\nomit_this_for_properties = true\nomit_this_for_methods = true\nomit_this_for_events = true");
        config.Format.Qualification.OmitThisForFields.Should().BeTrue();
        config.Format.Qualification.OmitThisForProperties.Should().BeTrue();
        config.Format.Qualification.OmitThisForMethods.Should().BeTrue();
        config.Format.Qualification.OmitThisForEvents.Should().BeTrue();
    }
}
