using Spectre.Console.Cli;

namespace Styly.Cli;

public sealed class CheckCommand : AsyncCommand<DiagnosticSettings>
{
    public override Task<int> ExecuteAsync(CommandContext context, DiagnosticSettings settings, CancellationToken cancellationToken)
        => DiagnosticCommandRunner.RunAsync(settings, fix: false, cancellationToken);
}
