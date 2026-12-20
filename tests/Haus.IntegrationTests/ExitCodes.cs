namespace Haus.IntegrationTests;

internal static class ExitCodes
{
    public const int Success = 0;
    public const int Failure = 1;

    /// <summary>Spectre.Console.Cli exits with -1 when settings validation fails.</summary>
    public const int InvalidSettings = 255;
}
