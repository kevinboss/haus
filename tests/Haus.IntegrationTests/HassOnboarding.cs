using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Haus.IntegrationTests;

/// <summary>
/// Walks a fresh Home Assistant through onboarding, as the frontend does on first start.
/// </summary>
internal static class HassOnboarding
{
    private const string User = "haustest";

    /// <summary>Creates the owner account and returns an access token for it.</summary>
    public static async Task<string> CreateUserAsync(string url)
    {
        using var http = new HttpClient { BaseAddress = new Uri(url) };
        var clientId = $"{url}/";

        var user = await PostAsync(
            http,
            "/api/onboarding/users",
            new
            {
                client_id = clientId,
                name = "haus test",
                username = User,
                password = Convert.ToBase64String(Guid.NewGuid().ToByteArray()),
                language = "en",
            }
        );
        var token = await TokenAsync(http, clientId, user.GetProperty("auth_code").GetString()!);

        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await PostAsync(http, "/api/onboarding/core_config", new { });
        await PostAsync(http, "/api/onboarding/analytics", new { });
        await PostAsync(
            http,
            "/api/onboarding/integration",
            new { client_id = clientId, redirect_uri = $"{clientId}?auth_callback=1" }
        );
        return token;
    }

    private static async Task<string> TokenAsync(HttpClient http, string clientId, string code)
    {
        using var response = await http.PostAsync(
            "/auth/token",
            new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code",
                    ["code"] = code,
                    ["client_id"] = clientId,
                }
            )
        );
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("access_token").GetString()!;
    }

    private static async Task<JsonElement> PostAsync(HttpClient http, string path, object body)
    {
        using var response = await http.PostAsJsonAsync(path, body);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
