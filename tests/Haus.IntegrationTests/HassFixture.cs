using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Haus.IntegrationTests;

/// <summary>
/// One Home Assistant container for the whole test run, set up from <c>hass-config</c>
/// and onboarded with a test user, so tests run <c>haus</c> against it with a token.
/// </summary>
public sealed class HassFixture : IAsyncLifetime
{
    private const int HassPort = 8123;
    private const string ConfigPath = "/config";
    private const string ConfigFile = $"{ConfigPath}/configuration.yaml";

    private readonly string _xdgConfigHome = Directory.CreateTempSubdirectory("haus-it-").FullName;

    private IContainer? _container;

    public string Url { get; private set; } = "";

    public string Token { get; private set; } = "";

    private IContainer Container =>
        _container ?? throw new InvalidOperationException("Home Assistant has not started.");

    public async ValueTask InitializeAsync()
    {
        _container = new ContainerBuilder(ImageFromDockerfile())
            .WithPortBinding(HassPort, assignRandomHostPort: true)
            .WithResourceMapping(
                DirectoryPath.Of(Path.Combine(AppContext.BaseDirectory, "hass-config")),
                DirectoryPath.Of(ConfigPath)
            )
            .WithWaitStrategy(
                Wait.ForUnixContainer()
                    .UntilHttpRequestIsSucceeded(r =>
                        r.ForPort(HassPort).ForPath("/api/onboarding")
                    )
            )
            .Build();
        await _container.StartAsync();

        Url = $"http://{_container.Hostname}:{_container.GetMappedPublicPort(HassPort)}";
        Token = await HassOnboarding.CreateUserAsync(Url);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
        Directory.Delete(_xdgConfigHome, recursive: true);
    }

    public Task<HausRun> HausAsync(params string[] args) =>
        HausRun.StartAsync(args, Url, Token, _xdgConfigHome);

    /// <summary>Runs <c>haus</c> and fails the test unless it succeeds.</summary>
    public async Task<HausRun> SucceedsAsync(params string[] args)
    {
        var run = await HausAsync(args);
        Assert.True(run.ExitCode == ExitCodes.Success, run.ToString());
        return run;
    }

    /// <summary>Comments out a line of configuration.yaml until the result is disposed.</summary>
    public async Task<IAsyncDisposable> CommentOutAsync(string line)
    {
        await SedAsync($"s|^{line}$|# {line}|");
        return new Restore(() => SedAsync($"s|^# {line}$|{line}|"));
    }

    private async Task SedAsync(string expression)
    {
        var result = await Container.ExecAsync(["sed", "-i", expression, ConfigFile]);
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"sed failed: {result.Stderr}");
    }

    private static string ImageFromDockerfile()
    {
        var dockerfile = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Dockerfile"));
        return dockerfile.Single(l => l.StartsWith("FROM ", StringComparison.Ordinal))[5..].Trim();
    }

    private sealed class Restore(Func<Task> restore) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() => await restore();
    }
}
