using System.Diagnostics;

namespace Styly.Diagnostics;

public sealed record SdkResult(int ExitCode, string Output);

public static class SdkDiagnostics
{
    public static IReadOnlyList<string> BuildArguments(string path)
    {
        return [
        "build", path, "--no-incremental", "--verbosity", "minimal",
        "-p:EnableNETAnalyzers=true", "-p:AnalysisLevel=latest-all"
    ];
    }

    public static IReadOnlyList<string> FixArguments(string path, IEnumerable<string>? ruleIds = null, IEnumerable<string>? includeFiles = null)
    {
        string[] ids = [.. ruleIds ?? SupportedDiagnostics.SdkFixableRuleIds];
        if (ids.Length == 0 || ids.Any(id => !SupportedDiagnostics.Rules.TryGetValue(id, out var rule) || !rule.OfferSdkFix))
        {
            throw new ArgumentException("dotnet format requires at least one SDK-fixable rule.", nameof(ruleIds));
        }

        return
        [
            "format", "analyzers", path, "--diagnostics",
            .. ids,
            "--severity", "info", "--verbosity", "minimal",
            .. IncludeArguments(includeFiles)
        ];
    }

    // `--include` takes a space-separated list of relative paths/globs in
    // `dotnet format`; keep it last so following options cannot be mistaken
    // for include values. Each path is a separate argv entry (no shell).
    private static IEnumerable<string> IncludeArguments(IEnumerable<string>? includeFiles)
    {
        if (includeFiles is null)
        {
            yield break;
        }

        string[] files = [.. includeFiles
            .SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.Ordinal)];
        if (files.Length == 0)
        {
            yield break;
        }

        yield return "--include";
        foreach (string file in files)
        {
            yield return file;
        }
    }

    /// <summary>
    /// Recompile the affected project with a SARIF error log, giving exact
    /// diagnostic spans for the native xUnit1051 fallback. Dependencies were
    /// built during verification; rebuilding them here would make their C#
    /// compilers overwrite the same ErrorLog file (sometimes concurrently).
    /// </summary>
    public static IReadOnlyList<string> SarifBuildArguments(string path, string sarifPath)
    {
        return [
        .. BuildArguments(path),
        "--no-dependencies",
        $"-p:ErrorLog={sarifPath}"
    ];
    }

    // Task.WaitAsync(TimeSpan, CancellationToken) exists on net6.0+ only.
    public static IReadOnlyList<string> TargetFrameworkArguments(string projectFile)
    {
        return ["msbuild", projectFile, "-nologo", "-getProperty:TargetFramework"];
    }

    public static Task<SdkResult> RunAsync(IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        return RunCoreAsync(arguments, cancellationToken, enableLatestAnalyzers: true);
    }

    public static Task<SdkResult> RunEditorConfigAsync(IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        return RunCoreAsync(arguments, cancellationToken, enableLatestAnalyzers: false);
    }

    private static async Task<SdkResult> RunCoreAsync(IEnumerable<string> arguments, CancellationToken cancellationToken, bool enableLatestAnalyzers)
    {
        ProcessStartInfo info = new("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        // Existing diagnostic commands explicitly request latest SDK analysis.
        // The EditorConfig command respects the target project's own settings instead.
        if (enableLatestAnalyzers)
        {
            info.Environment["EnableNETAnalyzers"] = "true";
            info.Environment["AnalysisLevel"] = "latest-all";
        }
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(info)
            ?? throw new InvalidOperationException("Could not start the .NET SDK.");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
            return new(process.ExitCode, (await stdout) + Environment.NewLine + (await stderr));
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
            throw;
        }
    }
}
