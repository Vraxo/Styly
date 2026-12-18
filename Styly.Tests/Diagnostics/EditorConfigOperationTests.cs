using Styly.Diagnostics;

namespace Styly.Tests.Diagnostics;

public class EditorConfigOperationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EditorConfigOperation_UsesSdkFormatAndOnlyWritesWhenExplicitlyRequested(bool fix)
    {
        List<string> arguments = [];
        using CancellationTokenSource cancellation = new();
        EditorConfigOperation operation = new((args, token) =>
        {
            arguments.AddRange(args);
            Assert.Equal(cancellation.Token, token);
            return Task.FromResult(new SdkResult(3, "SDK output"));
        });

        SdkResult result = await operation.RunAsync("App.slnx", fix, cancellation.Token);
        Assert.Equal(3, result.ExitCode);
        Assert.Equal("SDK output", result.Output);
        Assert.Equal("format", arguments[0]);
        Assert.Contains("App.slnx", arguments);
        Assert.Contains("--severity", arguments);
        Assert.Contains("info", arguments);
        Assert.Equal(!fix, arguments.Contains("--verify-no-changes"));
    }

    [Fact]
    public void EditorConfigOperation_SettingsDefaultToVerificationAndValidateTheTarget()
    {
        Styly.Cli.EditorConfigSettings settings = new();
        Assert.False(settings.Fix);
        Assert.True(settings.Validate().Successful);
        settings.Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        Assert.False(settings.Validate().Successful);
    }

    [Fact]
    public async Task EditorConfigOperation_CancellationReachesSdkRunner()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        EditorConfigOperation operation = new((_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new SdkResult(0, ""));
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            operation.RunAsync("App.csproj", false, cancellation.Token));
    }
}
