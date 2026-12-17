using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Modifier;

public class ConservativeModifierTests
{
    [Fact]
    public void AddsInternalOnlyForNonPartialTopLevelTypes()
    {
        const string source = "class C { class Nested {} } struct S {} interface I {} enum E { A } partial class P {}";
        FormatOptions o = new(); o.Modifiers.AddInternalToTopLevelTypes = true;
        string text = CodeFormatter.Reformat(source, o);
        var types = CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>().ToArray();
        Assert.All(types.Where(t => t.Identifier.ValueText is "C" or "S" or "I" or "E"), t => Assert.Contains(t.Modifiers, m => m.IsKind(SyntaxKind.InternalKeyword)));
        Assert.DoesNotContain(types.Single(t => t.Identifier.ValueText == "Nested").Modifiers, m => m.IsKind(SyntaxKind.InternalKeyword));
        Assert.DoesNotContain(types.Single(t => t.Identifier.ValueText == "P").Modifiers, m => m.IsKind(SyntaxKind.InternalKeyword));
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void ReadonlyChangesAreLimitedToEmptyStructsUnreadFieldsAndLiteralMembers()
    {
        const string source = "struct Empty {} struct S { private int unused = 1; private int used = 2; int Value() => 1; int Read() => used; } partial struct P { private int x = 1; }";
        FormatOptions o = new();
        o.Modifiers.PreferReadonlyEmptyStructs = true; o.Modifiers.PreferReadonlyUnusedPrivateFields = true; o.Modifiers.PreferReadonlyLiteralStructMembers = true; o.Modifiers.AddInternalToTopLevelTypes = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        Assert.Contains(root.DescendantNodes().OfType<StructDeclarationSyntax>().Single(t => t.Identifier.ValueText == "Empty").Modifiers, m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        var fields = root.DescendantNodes().OfType<FieldDeclarationSyntax>().ToArray();
        Assert.Contains(fields[0].Modifiers, m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        Assert.DoesNotContain(fields[1].Modifiers, m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        Assert.DoesNotContain(fields[2].Modifiers, m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
        Assert.Contains(methods[0].Modifiers, m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        Assert.DoesNotContain(methods[1].Modifiers, m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void MarksOnlyClearlyReadPrivateIntegerFieldsReadonly()
    {
        const string source = "class C { private int read = 1; private int written = 2; private int passed = 3; private int accessed = 4; int Read() => read + 1; void Change() { written++; Use(ref passed); _ = this.accessed; } void Use(ref int x) {} } partial class P { private int x = 1; int M() => x; } class Outer { class Inner { private int y = 1; int M() => y; } }";
        FormatOptions options = new(); options.Modifiers.PreferReadonlyUnmodifiedPrivateIntegerFields = true;
        string formatted = CodeFormatter.Reformat(source, options);
        var fields = CSharpSyntaxTree.ParseText(formatted).GetRoot().DescendantNodes().OfType<FieldDeclarationSyntax>().ToArray();
        Assert.Contains(fields.Single(f => f.Declaration.Variables[0].Identifier.ValueText == "read").Modifiers, m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
        Assert.All(fields.Where(f => f.Declaration.Variables[0].Identifier.ValueText != "read"), f => Assert.DoesNotContain(f.Modifiers, m => m.IsKind(SyntaxKind.ReadOnlyKeyword)));
        Assert.Equal(formatted, CodeFormatter.Reformat(formatted, options));
    }

    [Fact]
    public void ReadonlyIntegerRuleSkipsDirectivesAndAttributes()
    {
        const string source = "#if true\nclass C { private int x = 1; int M() => x; }\n#endif";
        FormatOptions options = new(); options.Modifiers.PreferReadonlyUnmodifiedPrivateIntegerFields = true;
        Assert.DoesNotContain("readonly", CodeFormatter.Reformat(source, options));
        Assert.DoesNotContain("readonly", CodeFormatter.Reformat("[System.Serializable] class C { private int x = 1; int M() => x; }", options));
    }

    [Fact]
    public void OptionsDefaultOffAndAreConfigurable()
    {
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Modifiers.AddInternalToTopLevelTypes);
        var config = ConfigurationToml.Deserialize("[format.modifiers]\nadd_internal_to_top_level_types = true\nprefer_readonly_empty_structs = true\nprefer_readonly_unused_private_fields = true\nprefer_readonly_literal_struct_members = true");
        Assert.True(config.Format.Modifiers.PreferReadonlyUnusedPrivateFields);
        Assert.False(config.Format.Modifiers.PreferReadonlyUnmodifiedPrivateIntegerFields);
        Assert.True(ConfigurationToml.Deserialize("[format.modifiers]\nprefer_readonly_unmodified_private_integer_fields = true").Format.Modifiers.PreferReadonlyUnmodifiedPrivateIntegerFields);
    }
}
