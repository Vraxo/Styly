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

    public static IReadOnlyList<string> FixArguments(string path, IEnumerable<string>? ruleIds = null)
    {
        return [
        "format", "analyzers", path, "--diagnostics",
        .. ruleIds ?? SupportedDiagnostics.FixableRuleIds,
        "--severity", "info", "--verbosity", "minimal"
    ];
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
