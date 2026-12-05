using System.Runtime.InteropServices;
using CoreFoundation;
using UIKit;

namespace AppLauncher;

public static class Program
{
    private const int SignalHangUp = 1;
    private const int SignalInterrupt = 2;
    private const int SignalTerminate = 15;

    private static readonly IntPtr SignalIgnore = new(1);

    // Zdroje musí žít po celou dobu běhu, jinak je GC uvolní a signál se přestane zachytávat.
    private static readonly List<DispatchSource.SignalMonitor> SignalMonitors = new();

    [DllImport("libc", EntryPoint = "signal")]
    private static extern IntPtr SetSignalHandler(int signal, IntPtr handler);

    private static void Main(string[] args)
    {
        Services.VelopackBootstrap.Run();
        Services.ShellEnvironment.Initialize();

        // Po pádu nebo Force Quit předchozí instance mohly zůstat běžet osiřelé projekty.
        Services.ChildProcessTracker.CleanupOrphans();
        WatchTerminationSignals();

        UIApplication.Main(args, null, typeof(AppDelegate));
    }

    /// <summary>
    /// SIGTERM (např. odhlášení, <c>kill</c>), SIGINT a SIGHUP by AppLauncher ukončily bez úklidu
    /// a spuštěné projekty by osiřely. Signál se proto zachytí přes GCD a aplikace se ukončí
    /// standardní cestou (WillTerminate), která projekty zastaví.
    /// </summary>
    private static void WatchTerminationSignals()
    {
        foreach (int signal in new[] { SignalTerminate, SignalInterrupt, SignalHangUp })
        {
            SetSignalHandler(signal, SignalIgnore);

            DispatchSource.SignalMonitor monitor = new(signal, DispatchQueue.MainQueue);
            monitor.SetEventHandler(() =>
            {
                Console.Error.WriteLine($"AppLauncher: zachycen signál {signal}, ukončuji spuštěné projekty.");
                App.QuitWithProjects();
            });
            monitor.Resume();

            SignalMonitors.Add(monitor);
        }
    }
}
