namespace Haus.IntegrationTests;

internal static class ExitCodes
{
    public const int Success = 0;
    public const int Failure = 1;

    /// <summary>A command line that does not parse or validate.</summary>
    public const int InvalidSettings = 255;
}
