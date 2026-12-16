using Haus.Auth;

namespace Haus.Tests.Auth;

public sealed class BrowserHelperTests
{
    private static Func<string, string?> Env(params (string Name, string Value)[] variables) =>
        name => variables.FirstOrDefault(v => v.Name == name).Value;

    [Theory]
    [InlineData("DISPLAY", ":0")]
    [InlineData("WAYLAND_DISPLAY", "wayland-0")]
    public void Linux_with_a_display_is_not_headless(string name, string value)
    {
        Assert.False(BrowserHelper.IsHeadless(Env((name, value)), isLinux: true));
    }

    [Fact]
    public void Linux_without_a_display_is_headless()
    {
        Assert.True(BrowserHelper.IsHeadless(Env(("DISPLAY", "")), isLinux: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ssh_session_is_headless_even_with_a_display(bool isLinux)
    {
        var env = Env(
            ("DISPLAY", "localhost:10.0"),
            ("SSH_CONNECTION", "10.0.0.2 51234 10.0.0.1 22")
        );

        Assert.True(BrowserHelper.IsHeadless(env, isLinux));
    }

    [Fact]
    public void Other_platforms_without_ssh_are_not_headless()
    {
        Assert.False(BrowserHelper.IsHeadless(Env(), isLinux: false));
    }
}
