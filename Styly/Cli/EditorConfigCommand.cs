using Spectre.Console;
using Spectre.Console.Cli;
using Styly.Diagnostics;

namespace Styly.Cli;

/// <summary>Run the SDK's EditorConfig-aware formatting and available code fixes.</summary>
public sealed class EditorConfigCommand : AsyncCommand<EditorConfigSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, EditorConfigSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            AnsiConsole.WriteLine(settings.Fix
                ? "Applying available SDK formatting and analyzer fixes. Review your diff and run tests."
                : "Checking available SDK formatting and analyzer fixes; project build targets may run.");
            EditorConfigOperation operation = new(SdkDiagnostics.RunEditorConfigAsync);
            SdkResult result = await operation.RunAsync(Path.GetFullPath(settings.Path), settings.Fix, cancellationToken);
            AnsiConsole.WriteLine(result.Output);
            return result.ExitCode;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"EditorConfig operation failed: {ex.Message}");
            return 2;
        }
    }
}
