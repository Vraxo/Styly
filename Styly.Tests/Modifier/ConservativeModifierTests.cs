using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Modifier;

public class ConservativeModifierTests
{
    [Fact]
    public void ConservativeModifier_AddsInternalOnlyForNonPartialTopLevelTypes()
    {
        const string source = "class C { class Nested {} } struct S {} interface I {} enum E { A } partial class P {}";
        FormatOptions o = new(); o.Modifiers.AddInternalToTopLevelTypes = true;
        string text = CodeFormatter.Reformat(source, o);
        var types = CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>().ToArray();
        types.Where(t => t.Identifier.ValueText is "C" or "S" or "I" or "E").Should().AllSatisfy(t => t.Modifiers.Should().Contain(m => m.IsKind(SyntaxKind.InternalKeyword)));
        types.Single(t => t.Identifier.ValueText == "Nested").Modifiers.Should().NotContain(m => m.IsKind(SyntaxKind.InternalKeyword));
        types.Single(t => t.Identifier.ValueText == "P").Modifiers.Should().NotContain(m => m.IsKind(SyntaxKind.InternalKeyword));
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void ConservativeModifier_ReadonlyChangesAreLimitedToEmptyStructsUnreadFieldsAndLiteralMembers()
    {
        const string source = "struct Empty {} struct S { private int unused = 1; private int used = 2; int Value() => 1; int Read() => used; } partial struct P { private int x = 1; }";
        FormatOptions o = new();
        o.Modifiers.PreferReadonlyEmptyStructs = true; o.Modifiers.PreferReadonlyUnusedPrivateFields = true; o.Modifiers.PreferReadonlyLiteralStructMembers = true; o.Modifiers.AddInternalToTopLevelTypes = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        root.DescendantNodes().OfType<StructDeclarationSyntax>().Single(t => t.Identifier.ValueText == "Empty").Modifiers.Should().Contain(m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        var fields = root.DescendantNodes().OfType<FieldDeclarationSyntax>().ToArray();
        fields[0].Modifiers.Should().Contain(m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        fields[1].Modifiers.Should().NotContain(m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        fields[2].Modifiers.Should().NotContain(m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
        methods[0].Modifiers.Should().Contain(m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        methods[1].Modifiers.Should().NotContain(m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void ConservativeModifier_OptionsDefaultOffAndAreConfigurable()
    {
        ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Modifiers.AddInternalToTopLevelTypes.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.modifiers]\nadd_internal_to_top_level_types = true\nprefer_readonly_empty_structs = true\nprefer_readonly_unused_private_fields = true\nprefer_readonly_literal_struct_members = true");
        config.Format.Modifiers.PreferReadonlyUnusedPrivateFields.Should().BeTrue();
    }
}
