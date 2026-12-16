using System.Diagnostics;

namespace Styly.Tests.Cli;

public class SolutionSemanticContextTests
{
    [Fact]
    public async Task FormatsDistinctProjectsAndRejectsAmbiguousOrUnmatchedFiles()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"styly-solution-{Guid.NewGuid():N}");
        string libraryDir = Path.Combine(directory, "src", "lib");
        string appDir = Path.Combine(directory, "src", "app");
        Directory.CreateDirectory(libraryDir);
        Directory.CreateDirectory(appDir);
        try
        {
            string configuration = Path.GetFileName(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..")));
            string framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
            string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string styly = Path.Combine(repository, "Styly", "bin", configuration, framework, "Styly.dll");
            string libProject = Path.Combine(libraryDir, "lib.csproj");
            string appProject = Path.Combine(appDir, "app.csproj");
            string libFile = Path.Combine(libraryDir, "Lib.cs");
            string appFile = Path.Combine(appDir, "App.cs");
            string solution = Path.Combine(directory, "Fixture.slnx");
            await File.WriteAllTextAsync(libProject, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>");
            await File.WriteAllTextAsync(appProject, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup><ItemGroup><ProjectReference Include=\"../lib/lib.csproj\" /></ItemGroup></Project>");
            const string libSource = "public class Lib{public int Read()=>1;}";
            const string appSource = "class App{int M(Lib x)=>x.Read();}";
            await File.WriteAllTextAsync(libFile, libSource);
            await File.WriteAllTextAsync(appFile, appSource);
            await File.WriteAllTextAsync(Path.Combine(directory, ".styly.toml"), "include = ['src/**/*.cs']\nexclude = ['**/obj/**', '**/bin/**']\n");
            await File.WriteAllTextAsync(solution, "<Solution><Project Path=\"src/lib/lib.csproj\" /><Project Path=\"src/app/app.csproj\" /></Solution>");
            var restore = await Run(directory, "restore", solution);
            Assert.True(restore.Code == 0, "error: " + restore.Output.Replace("\n", "\nerror: "));

            var check = await Run(directory, styly, "--solution", solution, "--check");
            Assert.NotEqual(0, check.Code);
            Assert.Contains("would change", check.Output);
            Assert.Equal(libSource, await File.ReadAllTextAsync(libFile));
            Assert.Equal(appSource, await File.ReadAllTextAsync(appFile));
            var format = await Run(directory, styly, "--solution", solution);
            Assert.True(format.Code == 0, "error: " + format.Output.Replace("\n", "\nerror: "));
            Assert.NotEqual(libSource, await File.ReadAllTextAsync(libFile));
            Assert.NotEqual(appSource, await File.ReadAllTextAsync(appFile));
            var clean = await Run(directory, styly, "--solution", solution, "--check");
            Assert.True(clean.Code == 0, "error: " + clean.Output.Replace("\n", "\nerror: "));

            string libBefore = await File.ReadAllTextAsync(libFile);
            string appBefore = await File.ReadAllTextAsync(appFile);
            await File.WriteAllTextAsync(appProject, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup><ItemGroup><ProjectReference Include=\"../lib/lib.csproj\" /><Compile Include=\"../lib/Lib.cs\" Link=\"Shared.cs\" /></ItemGroup></Project>");
            var linked = await Run(directory, styly, "--solution", solution);
            Assert.NotEqual(0, linked.Code);
            Assert.Contains("exactly once", linked.Output);
            Assert.Equal(libBefore, await File.ReadAllTextAsync(libFile));
            Assert.Equal(appBefore, await File.ReadAllTextAsync(appFile));

            await File.WriteAllTextAsync(appProject, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup><ItemGroup><ProjectReference Include=\"../lib/lib.csproj\" /></ItemGroup></Project>");
            string outside = Path.Combine(directory, "src", "Outside.cs");
            await File.WriteAllTextAsync(outside, "class Outside{} ");
            var unmatched = await Run(directory, styly, "--solution", solution);
            Assert.NotEqual(0, unmatched.Code);
            Assert.Contains("selected solution", unmatched.Output);
            Assert.Equal("class Outside{} ", await File.ReadAllTextAsync(outside));
            Assert.Equal(libBefore, await File.ReadAllTextAsync(libFile));
            Assert.Equal(appBefore, await File.ReadAllTextAsync(appFile));
            File.Delete(outside);

            await File.WriteAllTextAsync(libProject, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFrameworks>net11.0;net10.0</TargetFrameworks></PropertyGroup></Project>");
            var multiRestore = await Run(directory, "restore", solution);
            Assert.True(multiRestore.Code == 0, multiRestore.Output);
            var multiTarget = await Run(directory, styly, "--solution", solution);
            Assert.NotEqual(0, multiTarget.Code);
            Assert.Contains("Multi-targeted", multiTarget.Output);
            Assert.Equal(libBefore, await File.ReadAllTextAsync(libFile));
            Assert.Equal(appBefore, await File.ReadAllTextAsync(appFile));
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
        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        info.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        using Process process = Process.Start(info)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(45));
            await Task.WhenAll(stdout, stderr).WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (TimeoutException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            throw new InvalidOperationException($"error: timed out running dotnet {string.Join(" ", arguments)}");
        }
        return (process.ExitCode, await stdout + await stderr);
    }
}
