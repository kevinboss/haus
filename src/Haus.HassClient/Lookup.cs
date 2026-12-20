using System.Net;

namespace Haus.HassClient;

internal static class Lookup
{
    /// <summary>Whether <paramref name="get"/> finds its item, with a 404 meaning it does not.</summary>
    public static async Task<bool> FindsAsync(Func<Task> get)
    {
        try
        {
            await get();
            return true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }
}
