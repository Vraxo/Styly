using System.Diagnostics;

namespace Styly.Tests.Cli;

public class ProjectSemanticContextTests
{
    [Fact]
    public async Task ProjectLanguageVersionControlsConversionAndUnmatchedFilesFailClosed()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"styly-msbuild-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string config = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
            string configuration = Path.GetFileName(config);
            string framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
            string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string styly = Path.Combine(repository, "Styly", "bin", configuration, framework, "Styly.dll");
            Assert.True(File.Exists(styly), $"Styly executable not found: {styly}");
            string project = Path.Combine(directory, "test.csproj");
            string source = Path.Combine(directory, "C.cs");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><LangVersion>11</LangVersion></PropertyGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[format.collections]\nprefer_expression = true\n");
            await File.WriteAllTextAsync(source, "class C { int[] x = new int[] { 1 }; }");
            var restore = await Run(directory, "restore", project);
            Assert.True(restore.Code == 0, restore.Output);

            var oldVersion = await Run(directory, styly, "--project", project);
            Assert.True(oldVersion.Code == 0, oldVersion.Output);
            Assert.Contains("new int[]", await File.ReadAllTextAsync(source));

            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><LangVersion>12</LangVersion></PropertyGroup></Project>");
            var newVersion = await Run(directory, styly, "--project", project);
            Assert.True(newVersion.Code == 0, newVersion.Output);
            Assert.Contains("[ 1 ]", await File.ReadAllTextAsync(source));

            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><LangVersion>8</LangVersion></PropertyGroup></Project>");
            const string newerPattern = "class C { bool M(object o) => o is object; }";
            const string earlierFile = "class Earlier{}";
            string earlierPath = Path.Combine(directory, "A.cs");
            await File.WriteAllTextAsync(earlierPath, earlierFile);
            await File.WriteAllTextAsync(source, newerPattern);
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['*.cs']\n[format.expressions]\nprefer_null_check_over_object_type_check = true\n");
            var unsafeRewrite = await Run(directory, styly, "--project", project);
            Assert.NotEqual(0, unsafeRewrite.Code);
            Assert.Contains("compiler error", unsafeRewrite.Output);
            Assert.Equal(newerPattern, await File.ReadAllTextAsync(source));
            Assert.Equal(earlierFile, await File.ReadAllTextAsync(earlierPath));
            Assert.Contains("not written", unsafeRewrite.Output);
            var unsafeCheck = await Run(directory, styly, "--project", project, "--check");
            Assert.NotEqual(0, unsafeCheck.Code);
            Assert.Contains("compiler error", unsafeCheck.Output);
            Assert.Equal(newerPattern, await File.ReadAllTextAsync(source));
            Assert.Equal(earlierFile, await File.ReadAllTextAsync(earlierPath));
            File.Delete(earlierPath);

            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['*.cs']");
            await File.WriteAllTextAsync(earlierPath, earlierFile);
            await File.WriteAllTextAsync(source, "class C{}");
            var validBatch = await Run(directory, styly, "--project", project);
            Assert.True(validBatch.Code == 0, validBatch.Output);
            Assert.NotEqual(earlierFile, await File.ReadAllTextAsync(earlierPath));
            Assert.NotEqual("class C{}", await File.ReadAllTextAsync(source));
            File.Delete(earlierPath);

            string library = Path.Combine(directory, "lib");
            Directory.CreateDirectory(library);
            await File.WriteAllTextAsync(Path.Combine(library, "lib.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(library, "Widget.cs"), "public class Widget { public Widget() {} }");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup><ItemGroup><Compile Remove=\"lib/**/*.cs\" /><ProjectReference Include=\"lib/lib.csproj\" /></ItemGroup></Project>");
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs']\n[format.expressions]\nprefer_target_typed_new = true\n");
            const string referencedSource = "class C { Widget value = new Widget(); }";
            await File.WriteAllTextAsync(source, referencedSource);
            restore = await Run(directory, "restore", project);
            Assert.True(restore.Code == 0, restore.Output);
            var check = await Run(directory, styly, "--project", project, "--check");
            Assert.NotEqual(0, check.Code);
            Assert.Equal(referencedSource, await File.ReadAllTextAsync(source));
            var referenced = await Run(directory, styly, "--project", project);
            Assert.True(referenced.Code == 0, referenced.Output);
            Assert.Contains("new()", await File.ReadAllTextAsync(source));

            string beforeMultiTarget = await File.ReadAllTextAsync(source);
            await File.WriteAllTextAsync(Path.Combine(directory, "Directory.Build.props"), "<Project><PropertyGroup><TargetFrameworks>net11.0;net10.0</TargetFrameworks></PropertyGroup></Project>");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            var multiTarget = await Run(directory, styly, "--project", project);
            Assert.NotEqual(0, multiTarget.Code);
            Assert.Contains("Multi-targeted", multiTarget.Output);
            Assert.Equal(beforeMultiTarget, await File.ReadAllTextAsync(source));
            File.Delete(Path.Combine(directory, "Directory.Build.props"));

            string before = await File.ReadAllTextAsync(source);
            await File.WriteAllTextAsync(Path.Combine(directory, "Outside.cs"), "class Outside{} ");
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['C.cs', 'Outside.cs']");
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup><ItemGroup><Compile Remove=\"Outside.cs\" /></ItemGroup></Project>");
            var unmatched = await Run(directory, styly, "--project", project);
            Assert.NotEqual(0, unmatched.Code);
            Assert.Contains("selected project", unmatched.Output);
            Assert.Equal(before, await File.ReadAllTextAsync(source));
            Assert.Equal("class Outside{} ", await File.ReadAllTextAsync(Path.Combine(directory, "Outside.cs")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task<(int Code, string Output)> Run(string directory, params string[] arguments)
    {
        ProcessStartInfo info = new("dotnet") { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in arguments) info.ArgumentList.Add(argument);
        using Process process = Process.Start(info)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output + await error);
    }
}
