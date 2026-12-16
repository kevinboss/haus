using System.Collections.Specialized;
using Haus.Auth;

namespace Haus.Tests.Auth;

public sealed class OAuthCallbackTests
{
    private const string State = "state-1";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<string?> ReadAsync(string input, StringWriter? output = null) =>
        OAuthCallback.ReadPastedCodeAsync(
            new StringReader(input),
            output ?? new StringWriter(),
            State,
            Ct
        );

    [Fact]
    public void Callback_with_the_expected_state_returns_the_code()
    {
        var query = new NameValueCollection { ["code"] = "abc", ["state"] = State };

        Assert.Equal("abc", OAuthCallback.GetCode(query, State));
    }

    [Fact]
    public void Callback_with_another_state_is_rejected()
    {
        var query = new NameValueCollection { ["code"] = "abc", ["state"] = "other" };

        var ex = Assert.Throws<InvalidOperationException>(() =>
            OAuthCallback.GetCode(query, State)
        );
        Assert.Contains("state mismatch", ex.Message);
    }

    [Fact]
    public void Callback_without_a_code_is_rejected()
    {
        var query = new NameValueCollection { ["state"] = State };

        var ex = Assert.Throws<InvalidOperationException>(() =>
            OAuthCallback.GetCode(query, State)
        );
        Assert.Contains("No authorization code", ex.Message);
    }

    [Fact]
    public async Task Pasted_redirect_url_yields_the_code()
    {
        var code = await ReadAsync($"  http://localhost:18123/?code=a%2Fb&state={State}  \n");

        Assert.Equal("a/b", code);
    }

    [Fact]
    public async Task Pasted_redirect_url_with_another_state_is_rejected()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ReadAsync("http://localhost:18123/?code=abc&state=other\n")
        );
        Assert.Contains("state mismatch", ex.Message);
    }

    [Fact]
    public async Task Other_lines_are_skipped_until_a_redirect_url_arrives()
    {
        var output = new StringWriter();

        var code = await ReadAsync(
            $"\nnot a url\nhttp://localhost:18123/\nhttp://localhost:18123/?code=abc&state={State}\n",
            output
        );

        Assert.Equal("abc", code);
        var hints = output.ToString().Split("That is not the").Length - 1;
        Assert.Equal(2, hints);
    }

    [Fact]
    public async Task End_of_input_returns_null()
    {
        Assert.Null(await ReadAsync(""));
    }
}
