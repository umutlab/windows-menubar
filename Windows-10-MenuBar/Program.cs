using System;
using Windows_10_MenuBar.Services;

namespace Windows_10_MenuBar;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Bekçi kopyası: arayüz yüklemeden yalnızca ana uygulamanın kapanmasını bekler
        if (args.Length == 2 && args[0] == TaskbarService.WatchdogArgument && int.TryParse(args[1], out int pid))
        {
            TaskbarService.RestoreAfterExit(pid);
            return 0;
        }

        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }
}
