using Microsoft.Win32;

namespace GcOverlay.Core.Settings;

/// <summary>The per-user "Start with Windows" entry. The installer task and the options checkbox control the same entry.</summary>
public interface IStartupRegistration
{
    bool IsEnabled();

    void SetEnabled(bool enabled);
}

/// <summary>HKCU\Software\Microsoft\Windows\CurrentVersion\Run, value <paramref name="valueName"/> = "<exe>" --autostart.</summary>
public sealed class RegistryStartupRegistration(string valueName, string exePath) : IStartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(valueName) is string { Length: > 0 };
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled)
        {
            key.SetValue(valueName, $"\"{exePath}\" --autostart", RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(valueName, throwOnMissingValue: false);
        }
    }
}

/// <summary>Where the app keeps its files (design 6.5).</summary>
public static class AppPaths
{
    public const string AppFolderName = "GcOverlay";

    public static string SettingsFile { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName, "settings.json");

    public static string LogFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName, "logs");

    public static string AppFolder => AppContext.BaseDirectory;
}
