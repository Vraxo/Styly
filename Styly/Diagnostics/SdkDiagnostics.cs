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

    public static IReadOnlyList<string> FixArguments(string path)
    {
        return [
        "format", "analyzers", path, "--diagnostics",
        .. SupportedDiagnostics.Rules.Values.Where(rule => rule.OfferSdkFix).Select(rule => rule.Id),
        "--severity", "info", "--verbosity", "minimal"
    ];
    }

    public static async Task<SdkResult> RunAsync(IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        ProcessStartInfo info = new("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        // SDK analyzers/code fixes ship with the SDK; no new analyzer package is added.
        // Environment properties also reach dotnet format's workspace evaluation.
        info.Environment["EnableNETAnalyzers"] = "true";
        info.Environment["AnalysisLevel"] = "latest-all";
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
