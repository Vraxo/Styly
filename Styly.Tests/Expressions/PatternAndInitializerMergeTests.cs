using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class PatternAndInitializerMergeTests
{
    [Fact]
    public void PatternAndInitializerMerge_CombinesIsAndStringCastWithoutChangingConflictingNames()
    {
        const string source = "class C { int s; void M(object x) { if (x is string) { string s = (string)x; System.Console.WriteLine(s); } } void N(object x) { if (x is string) { string t = (string)x; System.Console.WriteLine(t); } } }";
        FormatOptions o = new(); o.Expressions.PreferIsPatternOverStringCast = true;
        string text = CodeFormatter.Reformat(source, o);
        Assert.Contains("x is string s", text);
        Assert.Contains("x is string t", text);
        Assert.DoesNotContain("(string)x", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void PatternAndInitializerMerge_CombinesAsAndNullCheckOnlyWhenLocalDoesNotEscapeTrueBranch()
    {
        const string source = "class C { void M(object x) { string s = x as string; if (s is not null) { System.Console.WriteLine(s); } } void N(object x) { string t = x as string; if (t is not null) { System.Console.WriteLine(t); } System.Console.WriteLine(t); } }";
        FormatOptions o = new(); o.Expressions.PreferIsPatternOverStringAsNullCheck = true;
        string text = CodeFormatter.Reformat(source, o);
        Assert.Contains("x is string s", text);
        Assert.Contains("t = x as string", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void PatternAndInitializerMerge_MergesIntegerFieldAndListAddButSkipsPropertiesAndCapturedLocals()
    {
        const string source = "using System.Collections.Generic; class Box { public int Value; public int Property { get; set; } } class C { Box M() { Box b = new Box(); b.Value = 1; return b; } List<int> L() { List<int> xs = new List<int>(); xs.Add(2); return xs; } Box N() { Box b = new Box(); b.Property = 1; return b; } Box P() { Box b = new Box(); System.Func<Box> f = () => b; b.Value = 1; return b; } }";
        FormatOptions o = new(); o.Expressions.PreferIntegerFieldObjectInitializer = true; o.Expressions.PreferListIntegerCollectionInitializer = true;
        string text = CodeFormatter.Reformat(source, o);
        var creations = CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<ObjectCreationExpressionSyntax>().ToArray();
        Assert.NotNull(creations[0].Initializer);
        Assert.NotNull(creations[1].Initializer);
        Assert.Null(creations[2].Initializer);
        Assert.Null(creations[3].Initializer);
        Assert.Contains("b.Property = 1", text);
        Assert.Equal(text, CodeFormatter.Reformat(text, o));
    }

    [Fact]
    public void PatternAndInitializerMerge_RulesDefaultOffAndReadFromToml()
    {
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Expressions.PreferIntegerFieldObjectInitializer);
        var config = ConfigurationToml.Deserialize("[format.expressions]\nprefer_is_pattern_over_string_cast = true\nprefer_is_pattern_over_string_as_null_check = true\nprefer_integer_field_object_initializer = true\nprefer_list_integer_collection_initializer = true");
        Assert.True(config.Format.Expressions.PreferIsPatternOverStringCast);
        Assert.True(config.Format.Expressions.PreferListIntegerCollectionInitializer);
    }
}
