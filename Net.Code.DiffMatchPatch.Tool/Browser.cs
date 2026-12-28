using System.ComponentModel;
using System.Diagnostics;

namespace Net.Code.DiffMatchPatch.Tool;

internal static class Browser
{
    /// <summary>Opens an address in the person's browser; without one, the printed address is enough.</summary>
    public static void Open(Uri address)
    {
        try
        {
            var start = OperatingSystem.IsWindows() ? new ProcessStartInfo(address.ToString()) { UseShellExecute = true }
                : new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open", [address.ToString()]) { RedirectStandardError = true, RedirectStandardOutput = true };
            using var process = Process.Start(start);
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
        }
    }
}
