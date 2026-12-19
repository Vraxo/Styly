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
            token.Should().Be(cancellation.Token);
            return Task.FromResult(new SdkResult(3, "SDK output"));
        });

        SdkResult result = await operation.RunAsync("App.slnx", fix, cancellation.Token);
        result.ExitCode.Should().Be(3);
        result.Output.Should().Be("SDK output");
        arguments[0].Should().Be("format");
        arguments.Should().Contain("App.slnx");
        arguments.Should().Contain("--severity");
        arguments.Should().Contain("info");
        arguments.Contains("--verify-no-changes").Should().Be(!fix);
    }

    [Fact]
    public void EditorConfigOperation_SettingsDefaultToVerificationAndValidateTheTarget()
    {
        Styly.Cli.EditorConfigSettings settings = new();
        settings.Fix.Should().BeFalse();
        settings.Validate().Successful.Should().BeTrue();
        settings.Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        settings.Validate().Successful.Should().BeFalse();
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
        await ((Func<Task>)(() =>
            operation.RunAsync("App.csproj", false, cancellation.Token))).Should().ThrowAsync<OperationCanceledException>();
    }
}
