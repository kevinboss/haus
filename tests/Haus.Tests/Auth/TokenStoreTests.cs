using Haus.Auth;

namespace Haus.Tests.Auth;

public sealed class TokenStoreTests
{
    private const string XdgConfigHome = "XDG_CONFIG_HOME";

    [Fact]
    public async Task Tokens_go_to_the_config_folder_even_when_it_does_not_exist_yet()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "XDG_CONFIG_HOME only applies on Linux.");

        var root = Path.Combine(Path.GetTempPath(), $"haus-tests-{Guid.NewGuid():N}");
        var configHome = Path.Combine(root, "config");
        var original = Environment.GetEnvironmentVariable(XdgConfigHome);
        Environment.SetEnvironmentVariable(XdgConfigHome, configHome);
        try
        {
            var token = new TokenData("http://ha.test:8123", "r", "a", DateTimeOffset.UnixEpoch);

            await TokenStore.SaveAsync(token, TestContext.Current.CancellationToken);

            var expected = Path.Combine(configHome, "haus", "tokens.json");
            Assert.Equal(expected, TokenStore.FilePath);
            Assert.True(File.Exists(expected));
            Assert.Equal(token, await TokenStore.LoadAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            Environment.SetEnvironmentVariable(XdgConfigHome, original);
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
