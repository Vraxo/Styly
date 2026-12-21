namespace Styly.Diagnostics;

/// <summary>Delegate EditorConfig-aware checks and fixes to the installed .NET SDK.</summary>
public sealed class EditorConfigOperation(Func<IEnumerable<string>, CancellationToken, Task<SdkResult>> execute)
{
    public static IReadOnlyList<string> Arguments(string path, bool fix)
    {
        return fix
            ? ["format", path, "--severity", "info", "--verbosity", "normal"]
            : ["format", path, "--severity", "info", "--verbosity", "normal", "--verify-no-changes"];
    }

    public Task<SdkResult> RunAsync(string path, bool fix, CancellationToken cancellationToken)
    {
        return execute(Arguments(path, fix), cancellationToken);
    }
}
