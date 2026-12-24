using System.Threading;
using Windows_10_MenuBar.Helpers;
using Windows_10_MenuBar.Services;

namespace Windows_10_MenuBar;

public partial class App : System.Windows.Application
{
    public static TrayIconService? TrayIcon { get; private set; }
    public static MonitorManager? MonitorManager { get; private set; }

    /// <summary>
    /// Tüm arka plan servis loop'larını iptal etmek için kullanılır.
    /// OnExit'te Cancel() çağrılır.
    /// </summary>
    public static CancellationTokenSource AppCts { get; } = new();

    /// <summary>Kullanıcı gerçekten çıkmak istedi; pencereler kapanmayı engellemesin.</summary>
    public static bool IsQuitting { get; private set; }

    private MainWindow? _primaryWindow;
    private Mutex? _singleInstance;
    private System.Windows.Threading.DispatcherTimer? _taskbarTimer;

    internal const string InstanceMutexName = @"Local\Windows10MenuBar";

    public static void Quit()
    {
        IsQuitting = true;
        if (TrayIcon != null) TaskbarService.Restore(); // kapanışın bitmesini beklemeden (ikinci kopya dokunmasın)
        Current.Shutdown();
    }

    protected override void OnSessionEnding(System.Windows.SessionEndingCancelEventArgs e)
    {
        IsQuitting = true;
        base.OnSessionEnding(e);
        TaskbarService.Restore(); // oturum kapanırken OnExit'e sıra gelmeyebilir
    }

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) => Log.Error("beklenmeyen hata", args.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) Log.Error("arka plan hatası", ex);
        };
        ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

        // İkinci kopya ikinci bir AppBar alanı ayırmasın
        _singleInstance = new Mutex(true, InstanceMutexName, out bool isFirst);
        if (!isFirst)
        {
            Quit();
            return;
        }

        StartupService.Initialize(); // ayarlar okunmadan önce: switch gerçek durumu göstersin
        TrayIcon = new TrayIconService();

        var mainWindow = new MainWindow();
        _primaryWindow = mainWindow;
        MainWindow = mainWindow;

        // Çoklu monitör desteğini ayarlardan kontrol et
        if (mainWindow._viewModel.Settings.EnableMultiMonitor)
        {
            // MonitorManager tüm monitörleri yönetir
            MonitorManager = new MonitorManager(mainWindow._viewModel.Settings);
            MonitorManager.Initialize();
            
            // Primary window'u gizle (MonitorManager her monitörde bar açtı)
            mainWindow.Hide();
        }
        else
        {
            // Tek monitör modu - sadece primary window'u göster
            mainWindow.Show();
        }

        TrayIcon.VisibilityToggled += (_, isVisible) =>
        {
            if (mainWindow._viewModel.Settings.EnableMultiMonitor && MonitorManager != null)
            {
                // Çoklu monitör: tüm bar'ları göster/gizle
                var instances = MonitorManager.GetInstances();
                foreach (var instance in instances)
                {
                    if (isVisible) instance.Window.ShowBar();
                    else           instance.Window.HideBar();
                }
            }
            else
            {
                // Tek monitör
                if (isVisible) mainWindow.ShowBar();
                else           mainWindow.HideBar();
            }
            TrayIcon.SyncVisibility(isVisible);
        };

        // Explorer görev çubuğunu kendiliğinden geri getirebilir (Win tuşu, bildirim, yeniden başlama)
        _taskbarTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _taskbarTimer.Tick += (_, _) => UpdateTaskbar();
        _taskbarTimer.Start();
        UpdateTaskbar();
    }

    /// <summary>Bar gizliyken görev çubuğu geri gelir; kullanıcı ikisinden de yoksun kalmasın.</summary>
    internal static void UpdateTaskbar()
    {
        if (IsQuitting) return;
        bool barInUse = Current.Windows.OfType<MainWindow>().Any(w => w.IsVisible || w._isHiddenByFullscreen);
        TaskbarService.Apply(SettingsService.Current.HideTaskbar && barInUse);
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        // Kendi kaydetme olayı olmayan ayarlar (ör. hava durumu saydamlığı); ikinci kopya yazmasın
        if (TrayIcon != null)
        {
            SettingsService.Save();
            _taskbarTimer?.Stop();
            TaskbarService.Restore();
        }
        AppCts.Cancel();      // tüm loop'lara dur sinyali
        AppCts.Dispose();
        MonitorManager?.Dispose();
        TrayIcon?.Dispose();
        base.OnExit(e);
    }

    /// <summary>
    /// Çoklu monitör modunu aç/kapat
    /// </summary>
    public static void ToggleMultiMonitor(bool enable, MainWindow primaryWindow)
    {
        if (enable)
        {
            // Çoklu monitör modunu aktifleştir
            if (MonitorManager == null)
            {
                MonitorManager = new MonitorManager(primaryWindow._viewModel.Settings);
                MonitorManager.Initialize();
            }
            
            // Primary window'u gizle ve ayırdığı alanı bırak
            primaryWindow.HideBar();
        }
        else
        {
            // Çoklu monitör modunu kapat
            if (MonitorManager != null)
            {
                MonitorManager.Dispose();
                MonitorManager = null;
            }
            
            // Primary window'u göster; gizliyken seçilen görünümü alsın
            var settings = primaryWindow._viewModel.Settings;
            primaryWindow._viewModel.ShowLook(settings.Theme, settings.BarColor, settings.BarOpacity);
            primaryWindow.ShowBar();
        }
    }

    /// <summary>
    /// Tüm monitörleri senkronize et
    /// </summary>
    public static void SyncAllMonitors()
    {
        MonitorManager?.SyncAllBars();
    }

    /// <summary>
    /// Monitör profillerini eşitle
    /// </summary>
    public static void EqualizeMonitorProfiles()
    {
        MonitorManager?.EqualizeProfiles();
    }
}
