namespace Haus.Auth;

public interface IAuthService
{
    bool IsLoggedIn { get; }
    Task LoginAsync(string url, bool noBrowser, CancellationToken cancellationToken = default);
}
