using System.ComponentModel;
using System.Diagnostics;

namespace Haus.Auth;

public static class BrowserHelper
{
    private static readonly TimeSpan LauncherExitWait = TimeSpan.FromSeconds(3);

    /// <summary>
    /// True when a browser opened here would not reach the user: over SSH, or on Linux
    /// without an X11 or Wayland display.
    /// </summary>
    public static bool IsHeadless(Func<string, string?> getEnvironmentVariable, bool isLinux) =>
        IsSet(getEnvironmentVariable("SSH_CONNECTION"))
        || (
            isLinux
            && !IsSet(getEnvironmentVariable("DISPLAY"))
            && !IsSet(getEnvironmentVariable("WAYLAND_DISPLAY"))
        );

    public static bool TryOpen(string url)
    {
        try
        {
            using var launcher = Start(url);
            return launcher is null
                || !launcher.WaitForExit(LauncherExitWait)
                || launcher.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    private static Process? Start(string url)
    {
        if (OperatingSystem.IsLinux())
            return Process.Start(new ProcessStartInfo("xdg-open", url) { UseShellExecute = false });
        if (OperatingSystem.IsMacOS())
            return Process.Start(new ProcessStartInfo("open", url) { UseShellExecute = false });
        if (OperatingSystem.IsWindows())
            return Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        throw new Win32Exception("No known way to open a browser on this platform.");
    }

    private static bool IsSet(string? value) => !string.IsNullOrEmpty(value);
}
