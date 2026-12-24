using System;
using Microsoft.Win32;
using Windows_10_MenuBar.Helpers;

namespace Windows_10_MenuBar.Services;

/// <summary>Windows oturumu açılınca başlatma (yalnızca bu kullanıcı, yönetici izni gerekmez).</summary>
public static class StartupService
{
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "Windows10MenuBar";

    /// <summary>İlk açılışta etkinleştirir; sonra yalnızca taşınan exe'nin yolunu günceller.</summary>
    public static void Initialize()
    {
        var settings = SettingsService.Current;
        try
        {
            if (!settings.StartupInitialized)
            {
                // Görev Yöneticisi'nden kapatılmış kayda dokunma: Run değeri orada kalır ama başlatılmaz
                using var run = Registry.CurrentUser.CreateSubKey(RunKey);
                run.SetValue(ValueName, Command());
                settings.StartupInitialized = true;
                SettingsService.Save();
            }
            else
            {
                using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                if (run?.GetValue(ValueName) != null) run.SetValue(ValueName, Command());
            }
        }
        catch (Exception ex) { Log.Error("Windows ile başlat", ex); }
    }

    public static bool IsEnabled()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey);
        if (run?.GetValue(ValueName) == null) return false;
        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
        return !IsDisabledByTaskManager(approved?.GetValue(ValueName) as byte[]);
    }

    public static void SetEnabled(bool enable)
    {
        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        if (!enable)
        {
            run.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        run.SetValue(ValueName, Command());
        // Görev Yöneticisi'nden kapatılmışsa Run kaydı tek başına işe yaramaz
        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
        approved?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>StartupApproved: ilk baytın tek olması "devre dışı" demektir.</summary>
    public static bool IsDisabledByTaskManager(byte[]? approved) => approved is { Length: > 0 } && (approved[0] & 1) == 1;

    private static string Command() => $"\"{Environment.ProcessPath}\"";
}
