using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Windows_10_MenuBar.Helpers;
using Windows_10_MenuBar.Interop;

namespace Windows_10_MenuBar.Services;

/// <summary>
/// Windows görev çubuğunu gizler ve uygulama nasıl kapanırsa kapansın eski haline getirir.
///
/// Pencereyi gizlemek tek başına yetmez: ayırdığı alan boş kalır. Bu yüzden görev çubuğu ayrıca
/// "otomatik gizle" durumuna alınır; kullanıcının asıl tercihi dosyada saklanıp geri yüklenir.
/// </summary>
public static class TaskbarService
{
    public const string WatchdogArgument = "--taskbar-watchdog";

    private const int ABM_GETSTATE = 0x4;
    private const int ABM_SETSTATE = 0xA;
    private const int ABS_AUTOHIDE = 0x1;
    private const int SW_HIDE = 0;
    private const int SW_SHOWNA = 8;

    private static readonly string StateFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Windows10MenuBar", "taskbar.state");

    private static IntPtr _handledTaskbar; // Explorer yeniden başlarsa değişir
    private static Process? _watchdog;

    /// <summary>Sık çağrılabilir: yalnızca durum istenenden farklıysa bir şey yapar.</summary>
    public static void Apply(bool hide)
    {
        if (!hide)
        {
            Restore();
            return;
        }

        IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero) return; // Explorer henüz hazır değil

        // Kapanışta geri getirecek biri yoksa gizleme; bekçi kapatılmışsa yenisini başlat
        if (!EnsureWatchdog())
        {
            Restore();
            return;
        }

        if (taskbar != _handledTaskbar)
        {
            // Asıl durum yazılamadıysa dokunma; yoksa geri yüklenemez
            if (!SaveOriginalState()) return;
            SetState(taskbar, GetState() | ABS_AUTOHIDE);
            _handledTaskbar = taskbar;
        }

        foreach (IntPtr window in TaskbarWindows())
            if (IsWindowVisible(window)) ShowWindow(window, SW_HIDE);
    }

    /// <summary>Görev çubuğunu ve kullanıcının asıl ayarını geri getirir. Gizlenmemişse etkisizdir.</summary>
    public static void Restore()
    {
        if (_handledTaskbar == IntPtr.Zero && !File.Exists(StateFile)) return;
        try
        {
            foreach (IntPtr window in TaskbarWindows()) ShowWindow(window, SW_SHOWNA);

            IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
            if (taskbar == IntPtr.Zero) return; // dosya kalsın, sonraki açılış düzeltir

            if (File.Exists(StateFile))
            {
                SetState(taskbar, ParseState(File.ReadAllText(StateFile)));
                File.Delete(StateFile);
            }
            _handledTaskbar = IntPtr.Zero;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("görev çubuğu geri yükleme", ex);
        }
    }

    /// <summary>Bekçi: ana uygulama çökse veya zorla kapatılsa da görev çubuğu geri gelsin.</summary>
    public static void RestoreAfterExit(int pid)
    {
        try
        {
            using var parent = Process.GetProcessById(pid);
            parent.WaitForExit();
        }
        catch (ArgumentException) { } // çoktan kapanmış

        // Explorer de aynı anda çökmüş olabilir: geri gelene kadar en çok 3 dakika dene
        for (int attempt = 0; attempt < 180; attempt++)
        {
            Thread.Sleep(1000);
            if (Mutex.TryOpenExisting(App.InstanceMutexName, out var other))
            {
                other.Dispose(); // uygulama yeniden açılmış; görev çubuğu artık onun
                return;
            }
            Restore();
            if (!File.Exists(StateFile)) return;
        }
    }

    /// <summary>Bozuk dosyada görev çubuğu görünür kalacak şekilde varsayılana döner.</summary>
    public static int ParseState(string? text)
        => int.TryParse(text, out int state) && state is >= 0 and <= 3 ? state : 0;

    private static bool SaveOriginalState()
    {
        // Dosya zaten varsa önceki oturum düzgün kapanmamıştır; asıl tercih oradaki değerdir
        if (File.Exists(StateFile)) return true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!);
            File.WriteAllText(StateFile, GetState().ToString());
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("görev çubuğu durumu kaydedilemedi", ex);
            return false;
        }
    }

    private static bool EnsureWatchdog()
    {
        if (_watchdog is { HasExited: false }) return true;
        if (Environment.ProcessPath is not { } exe) return false;
        try
        {
            var info = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
            info.ArgumentList.Add(WatchdogArgument);
            info.ArgumentList.Add(Environment.ProcessId.ToString());
            _watchdog?.Dispose();
            _watchdog = Process.Start(info);
            return _watchdog != null;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Log.Error("görev çubuğu bekçisi", ex);
            SettingsService.Current.HideTaskbar = false; // saniyede dört kez yeniden deneme
            return false;
        }
    }

    private static List<IntPtr> TaskbarWindows()
    {
        var windows = new List<IntPtr>();
        foreach (string className in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            IntPtr window = IntPtr.Zero;
            while ((window = FindWindowEx(IntPtr.Zero, window, className, null)) != IntPtr.Zero)
                windows.Add(window);
        }
        return windows;
    }

    private static int GetState()
    {
        var data = new AppBarInterop.APPBARDATA { cbSize = Marshal.SizeOf<AppBarInterop.APPBARDATA>() };
        return (int)SHAppBarMessage(ABM_GETSTATE, ref data);
    }

    private static void SetState(IntPtr taskbar, int state)
    {
        var data = new AppBarInterop.APPBARDATA
        {
            cbSize = Marshal.SizeOf<AppBarInterop.APPBARDATA>(),
            hWnd   = taskbar,
            lParam = state,
        };
        SHAppBarMessage(ABM_SETSTATE, ref data);
    }

    [DllImport("shell32.dll")]
    private static extern UIntPtr SHAppBarMessage(int message, ref AppBarInterop.APPBARDATA data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? title);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? title);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);
}
