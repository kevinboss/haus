using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Haus.HassClient;

namespace Haus.Auth;

public sealed class AuthService : IAuthService, ITokenProvider
{
    private static readonly HttpClient SharedHttpClient = new();

    private const string EnvVarToken = "HASS_TOKEN";
    private const string EnvVarUrl = "HASS_URL";
    private const string AuthorizePath = "/auth/authorize";
    private const string TokenPath = "/auth/token";
    private const string SuccessHtml =
        "<html><body><h1>Login successful!</h1><p>You can close this tab and return to the terminal.</p></body></html>";

    private static string ManualLoginInstructions(string authorizeUrl) => $"""

        Open this URL in a browser on any device and log in:

          {authorizeUrl}

        Home Assistant then sends the browser to {AuthConstants.RedirectUri}?code=…&state=…
        If the browser runs on this machine, haus picks up the redirect by itself.
        If it runs on another device, the page fails to load. Copy the address from
        the address bar and paste it here.

        """;

    public bool IsLoggedIn =>
        (
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(EnvVarToken))
            && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(EnvVarUrl))
        ) || TokenStore.Exists;

    public async Task LoginAsync(
        string url,
        bool noBrowser,
        CancellationToken cancellationToken = default
    )
    {
        url = url.TrimEnd('/');

        var codeVerifier = PkceHelper.GenerateCodeVerifier();
        var codeChallenge = PkceHelper.ComputeCodeChallenge(codeVerifier);
        var state = PkceHelper.GenerateState();

        using var listener = new HttpListener();
        listener.Prefixes.Add(AuthConstants.RedirectUri);
        listener.Start();

        var authorizeUrl =
            $"{url}{AuthorizePath}"
            + $"?client_id={Uri.EscapeDataString(AuthConstants.ClientId)}"
            + $"&redirect_uri={Uri.EscapeDataString(AuthConstants.RedirectUri)}"
            + $"&response_type=code"
            + $"&code_challenge={codeChallenge}"
            + $"&code_challenge_method=S256"
            + $"&state={state}";

        var code = OpenBrowser(authorizeUrl, noBrowser)
            ? await WaitForCallbackAsync(listener, state, cancellationToken)
            : await WaitForCallbackOrPasteAsync(listener, authorizeUrl, state, cancellationToken);

        var tokenResult = await ExchangeCodeAsync(url, code, codeVerifier, cancellationToken);

        var tokenData = new TokenData(
            url,
            tokenResult.RefreshToken,
            tokenResult.AccessToken,
            DateTimeOffset.UtcNow.AddSeconds(tokenResult.ExpiresIn)
        );

        await TokenStore.SaveAsync(tokenData, cancellationToken);
    }

    public async Task<(string Url, string AccessToken)> GetAccessTokenAsync(
        CancellationToken cancellationToken = default
    )
    {
        var envToken = Environment.GetEnvironmentVariable(EnvVarToken);
        var envUrl = Environment.GetEnvironmentVariable(EnvVarUrl);
        if (!string.IsNullOrEmpty(envToken) && !string.IsNullOrEmpty(envUrl))
            return (envUrl.TrimEnd('/'), envToken);

        var tokenData = await TokenStore.LoadAsync(cancellationToken)
            ?? throw new InvalidOperationException(
                "Not logged in. Run `haus login` or set HASS_URL/HASS_TOKEN."
            );

        if (tokenData.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
            return (tokenData.Url, tokenData.AccessToken);

        return await RefreshTokenAsync(tokenData, cancellationToken);
    }

    private static async Task<string> WaitForCallbackAsync(
        HttpListener listener,
        string expectedState,
        CancellationToken cancellationToken
    )
    {
        var context = await listener.GetContextAsync().WaitAsync(cancellationToken);
        var query = context.Request.QueryString;

        var responseBytes = System.Text.Encoding.UTF8.GetBytes(SuccessHtml);
        context.Response.ContentType = "text/html";
        context.Response.ContentLength64 = responseBytes.Length;
        await context.Response.OutputStream.WriteAsync(responseBytes, cancellationToken);
        context.Response.Close();
        listener.Stop();

        return OAuthCallback.GetCode(query, expectedState);
    }

    private static bool OpenBrowser(string authorizeUrl, bool noBrowser)
    {
        if (noBrowser)
            return false;

        if (BrowserHelper.IsHeadless(Environment.GetEnvironmentVariable, OperatingSystem.IsLinux()))
        {
            Console.Error.WriteLine(
                "Running over SSH or without a display, so haus will not open a browser."
            );
            return false;
        }

        if (BrowserHelper.TryOpen(authorizeUrl))
            return true;

        Console.Error.WriteLine("Could not open a browser.");
        return false;
    }

    private static async Task<string> WaitForCallbackOrPasteAsync(
        HttpListener listener,
        string authorizeUrl,
        string expectedState,
        CancellationToken cancellationToken
    )
    {
        Console.Error.WriteLine(ManualLoginInstructions(authorizeUrl));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var callback = WaitForCallbackAsync(listener, expectedState, cts.Token);
        var paste = Task.Run(
            () =>
                OAuthCallback.ReadPastedCodeAsync(
                    Console.In,
                    Console.Error,
                    expectedState,
                    cts.Token
                ),
            cts.Token
        );

        if (await Task.WhenAny((Task)callback, paste) == paste && await paste is { } pastedCode)
        {
            await cts.CancelAsync();
            return pastedCode;
        }

        var code = await callback;
        Console.Error.WriteLine();
        return code;
    }

    private static async Task<OAuthTokenResponse> ExchangeCodeAsync(
        string url,
        string code,
        string codeVerifier,
        CancellationToken cancellationToken
    )
    {
        var response = await SharedHttpClient.PostAsync(
            $"{url}{TokenPath}",
            new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code",
                    ["code"] = code,
                    ["client_id"] = AuthConstants.ClientId,
                    ["code_verifier"] = codeVerifier,
                }
            ),
            cancellationToken
        );

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OAuthTokenResponse>(
            cancellationToken: cancellationToken
        ) ?? throw new InvalidOperationException("Empty token response.");
    }

    private static async Task<(string Url, string AccessToken)> RefreshTokenAsync(
        TokenData tokenData,
        CancellationToken cancellationToken
    )
    {
        var response = await SharedHttpClient.PostAsync(
            $"{tokenData.Url}{TokenPath}",
            new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = tokenData.RefreshToken,
                    ["client_id"] = AuthConstants.ClientId,
                }
            ),
            cancellationToken
        );

        response.EnsureSuccessStatusCode();
        var tokenResult = await response.Content.ReadFromJsonAsync<OAuthTokenResponse>(
            cancellationToken: cancellationToken
        ) ?? throw new InvalidOperationException("Empty token response.");

        var updated = tokenData with
        {
            AccessToken = tokenResult.AccessToken,
            ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(tokenResult.ExpiresIn),
        };

        await TokenStore.SaveAsync(updated, cancellationToken);
        return (updated.Url, updated.AccessToken);
    }

    private sealed record OAuthTokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("token_type")] string TokenType
    );
}
