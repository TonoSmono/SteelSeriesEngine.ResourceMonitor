using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace SteelSeriesEngine.ResourceMonitor.App.Services;

public enum PawnIoSetupResult { NotInstalled, Installed, RestartRequired }

/// <summary>
/// LibreHardwareMonitor reads CPU temperature, power and motherboard sensors through the PawnIO kernel driver.
/// The full package ships the official PawnIO setup next to the .exe; the light one does not.
/// </summary>
public static class PawnIoSetup
{
    public const string Website = "https://pawnio.eu/";
    private const string FileName = "PawnIO_setup.exe";
    private const int RestartRequiredExitCode = 3010; // ERROR_SUCCESS_REBOOT_REQUIRED

    public static bool IsDriverInstalled()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
            return key is not null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>True if the setup lies next to the .exe and is exactly the file this version was packaged with.</summary>
    public static bool IsBundled()
    {
        using var file = OpenVerified();
        return file is not null;
    }

    /// <summary>Shows the PawnIO setup (Windows asks for consent) and waits until it is closed.</summary>
    public static async Task<PawnIoSetupResult> RunAsync()
    {
        int exitCode = -1;
        try
        {
            // Kept open while the setup starts, so the verified file cannot be swapped before it gets elevated.
            using var file = OpenVerified();
            if (file is not null)
            {
                using var process = Process.Start(new ProcessStartInfo(file.Name) { UseShellExecute = true });
                if (process is not null)
                {
                    await process.WaitForExitAsync();
                    exitCode = process.ExitCode;
                }
            }
        }
        catch (Win32Exception)
        {
            // The user declined the Windows prompt
        }

        if (!IsDriverInstalled()) return PawnIoSetupResult.NotInstalled;
        return exitCode == RestartRequiredExitCode ? PawnIoSetupResult.RestartRequired : PawnIoSetupResult.Installed;
    }

    private static FileStream? OpenVerified()
    {
        string? expected = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "PawnIoSetupSha256")?.Value;
        string? folder = Path.GetDirectoryName(Environment.ProcessPath);
        if (expected is null || folder is null) return null;

        FileStream? file = null;
        try
        {
            file = new FileStream(Path.Combine(folder, FileName), FileMode.Open, FileAccess.Read, FileShare.Read);
            if (Convert.ToHexString(SHA256.HashData(file)).Equals(expected, StringComparison.OrdinalIgnoreCase))
                return file;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not bundled or not readable: the website is offered instead
        }

        file?.Dispose();
        return null;
    }
}
