using System.Collections.Specialized;
using System.Web;

namespace Haus.Auth;

public static class OAuthCallback
{
    private const string PastePrompt = "Redirect URL: ";

    public static string GetCode(NameValueCollection query, string expectedState)
    {
        if (query["state"] != expectedState)
            throw new InvalidOperationException("OAuth state mismatch — possible CSRF attack.");

        var code = query["code"];
        if (string.IsNullOrEmpty(code))
            throw new InvalidOperationException("No authorization code received.");

        return code;
    }

    /// <summary>
    /// Reads lines until one is a URL with a <c>code</c> parameter and returns its code,
    /// or returns null when the input ends first.
    /// </summary>
    public static async Task<string?> ReadPastedCodeAsync(
        TextReader input,
        TextWriter output,
        string expectedState,
        CancellationToken cancellationToken
    )
    {
        while (true)
        {
            output.Write(PastePrompt);
            var line = await input.ReadLineAsync(cancellationToken);
            if (line is null)
                return null;

            if (TryGetQuery(line, out var query))
                return GetCode(query, expectedState);

            if (!string.IsNullOrWhiteSpace(line))
                output.WriteLine(
                    $"That is not the {AuthConstants.RedirectUri}?code=…&state=… address. "
                        + "Copy it from the browser's address bar and paste it again."
                );
        }
    }

    private static bool TryGetQuery(string line, out NameValueCollection query)
    {
        query = new NameValueCollection();
        if (!Uri.TryCreate(line.Trim(), UriKind.Absolute, out var uri))
            return false;

        query = HttpUtility.ParseQueryString(uri.Query);
        return query["code"] is not null;
    }
}
