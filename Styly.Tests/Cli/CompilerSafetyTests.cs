using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Styly.Cli;

namespace Styly.Tests.Cli;

public class CompilerSafetyTests
{
    [Fact]
    public async Task DetectsAnErrorThatAppearsOnlyAfterBothChanges()
    {
        using AdhocWorkspace workspace = new();
        var project = workspace.AddProject("test", LanguageNames.CSharp)
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        var a = project.AddDocument("A.cs", "public class A {} ");
        var b = a.Project.AddDocument("B.cs", "public class B {} ");
        a = b.Project.GetDocument(a.Id)!;
        Assert.Null(await CompilerSafety.FindNewErrorAsync(a, "public class A : B {}", CancellationToken.None));
        Assert.Null(await CompilerSafety.FindNewErrorAsync(b, "public class B : A {}", CancellationToken.None));

        var stagedProject = a.WithText(SourceText.From("public class A : B {} ")).Project;
        var stagedB = stagedProject.GetDocument(b.Id)!;
        string? error = await CompilerSafety.FindNewErrorAsync(stagedB, "public class B : A {}", CancellationToken.None);
        Assert.NotNull(error);
        Assert.Contains("CS0146", error);
    }

    [Fact]
    public async Task DetectsCompilerErrorsInDependentProjects()
    {
        using AdhocWorkspace workspace = new();
        var a = workspace.AddProject("Library", LanguageNames.CSharp)
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        var b = a.Solution.AddProject("Consumer", "Consumer", LanguageNames.CSharp);
        var solution = b.AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location)).Solution
            .AddProjectReference(b.Id, new ProjectReference(a.Id));
        var library = solution.GetProject(a.Id)!.AddDocument("A.cs", "public class A { public int M() => 1; }");
        var consumer = library.Project.Solution.GetProject(b.Id)!.AddDocument("B.cs", "class B { int Read(A a) => a.M(); }");
        library = consumer.Project.Solution.GetDocument(library.Id)!;
        string? error = await CompilerSafety.FindNewErrorAsync(library, "public class A { public int N() => 1; }", CancellationToken.None);
        Assert.NotNull(error);
        Assert.Contains("Consumer", error);
        Assert.Contains("CS1061", error);
    }

    [Fact]
    public async Task CountsExistingErrorsRatherThanRejectingAnUnchangedDiagnostic()
    {
        using AdhocWorkspace workspace = new();
        var project = workspace.AddProject("test", LanguageNames.CSharp)
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        var document = project.AddDocument("C.cs", "class C { Missing a; }");
        Assert.Null(await CompilerSafety.FindNewErrorAsync(document, "class C {\n Missing a;\n}", CancellationToken.None));
        string? error = await CompilerSafety.FindNewErrorAsync(document, "class C { Missing a; Missing b; }", CancellationToken.None);
        Assert.NotNull(error);
        Assert.Contains("CS0246", error);
    }
    [Fact]
    public async Task ErrorInOneDocumentCannotMaskIdenticalNewErrorInAnother()
    {
        using AdhocWorkspace workspace = new();
        var project = workspace.AddProject("test", LanguageNames.CSharp)
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        var a = project.AddDocument("A.cs", "namespace X { class A { Missing field; } } namespace N { public class Missing {} }");
        var b = a.Project.AddDocument("B.cs", "namespace N { class B { Missing field; } }");
        a = b.Project.GetDocument(a.Id)!;
        string? error = await CompilerSafety.FindNewErrorAsync(a, "namespace X { class Missing {} class A {} }", CancellationToken.None);
        Assert.NotNull(error);
        Assert.Contains("CS0246", error);
    }

    [Fact]
    public async Task UnchangedErrorInOtherDocumentRemainsAcceptable()
    {
        using AdhocWorkspace workspace = new();
        var project = workspace.AddProject("test", LanguageNames.CSharp)
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        var a = project.AddDocument("A.cs", "class A {}");
        var b = a.Project.AddDocument("B.cs", "class B { Missing field; }");
        a = b.Project.GetDocument(a.Id)!;
        Assert.Null(await CompilerSafety.FindNewErrorAsync(a, "class A { }", CancellationToken.None));
    }
}
