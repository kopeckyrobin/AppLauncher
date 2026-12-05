#if WINDOWS
using AppLauncher.WinUI;
using Microsoft.UI.Windowing;
#endif

namespace AppLauncher;

public partial class App : Application
{
    private MainPage? _page;
#if MACCATALYST
    private MenuBarItem? _menuBarItem;
#endif

#if WINDOWS
    private TrayIcon? _trayIcon;
    private AppWindow? _appWindow;
    private bool _isExiting;
    private bool _hasAnnouncedBackground;
#endif

    public App()
    {
        this.InitializeComponent();
    }

    public void Shutdown()
    {
        this._page?.Shutdown();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Na macOS se okno zavírá, ale aplikace běží dál (v Docku a v horní liště). Nové okno
        // (klik na ikonu v Docku nebo "Otevřít") proto dostane stejnou stránku i se stavem běžících projektů.
        MainPage page = this._page ??= new MainPage();

        Window window = new(page)
        {
            Title = "AppLauncher",
            Width = 1320,
            Height = 860,
            MinimumWidth = 960,
            MinimumHeight = 600
        };

#if MACCATALYST
        this.EnsureMenuBarItem();
        window.Created += (_, _) => this.AttachMainWindowSoon();
        window.Activated += (_, _) => this._menuBarItem?.AttachMainWindow();
#else
        window.Destroying += (_, _) => page.Shutdown();
#endif

#if WINDOWS
        window.Destroying += (_, _) => this.ReleaseTrayIcon();
        window.HandlerChanged += (_, _) => this.AttachBackgroundMode(window);
#endif

        return window;
    }

#if MACCATALYST
    private void EnsureMenuBarItem()
    {
        if (this._menuBarItem is not null)
        {
            return;
        }

        try
        {
            this._menuBarItem = new MenuBarItem(() => this._page?.RunningLabel ?? String.Empty);
            this._menuBarItem.OpenRequested += (_, _) => this.ShowMainWindow();
            this._menuBarItem.StopAllRequested += (_, _) => this._page?.StopAll();
            this._menuBarItem.QuitRequested += (_, _) => QuitWithProjects();
            this._menuBarItem.ApplicationActivated += (_, _) => this.OnApplicationActivated();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("Ikonu v horní liště se nepodařilo vytvořit: " + exception.Message);
        }
    }

    /// <summary>
    /// Ukončí AppLauncher i se všemi spuštěnými projekty. Mac Catalyst nemá veřejné API pro
    /// ukončení aplikace a <c>[NSApp terminate:]</c> ignoruje, proto se proces ukončí přímo.
    /// </summary>
    public static void QuitWithProjects()
    {
        (Current as App)?.Shutdown();
        Services.ChildProcessTracker.KillAll();
        Environment.Exit(0);
    }

    private void AttachMainWindowSoon()
    {
        // NSWindow vzniká až po vytvoření scény, proto se připojí s malým zpožděním.
        this.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(300), () => this._menuBarItem?.AttachMainWindow());
    }

    /// <summary>Skryje hlavní okno (červené tlačítko / ⌘W) — AppLauncher zůstane jen v horní liště.</summary>
    public void HideMainWindow()
    {
        this._menuBarItem?.AttachMainWindow();
        this._menuBarItem?.HideMainWindow();
    }

    /// <summary>
    /// Volá se při aktivaci aplikace (např. znovu spuštěné z Finderu nebo Spotlightu): skryté okno
    /// se zase ukáže.
    /// </summary>
    private void OnApplicationActivated()
    {
        if (this._menuBarItem?.IsMainWindowHidden == true)
        {
            this.ShowMainWindow();
        }
    }

    public void ShowMainWindow()
    {
        if (this._menuBarItem?.ShowMainWindow() == true)
        {
            return;
        }

        MenuBarItem.ActivateApplication();

        Window? existing = this.Windows.FirstOrDefault();
        if (existing is not null)
        {
            this.ActivateWindow(existing);
            return;
        }

        this.OpenWindow(this.CreateWindow(null));
    }
#endif

#if WINDOWS
    private void AttachBackgroundMode(Window window)
    {
        if (this._appWindow is not null)
        {
            return;
        }

        if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window platformWindow)
        {
            return;
        }

        this._appWindow = platformWindow.AppWindow;

        if (this._appWindow is null)
        {
            return;
        }

        this._appWindow.Closing += this.OnAppWindowClosing;

        this._trayIcon = new TrayIcon("AppLauncher", "Otevřít AppLauncher", "Ukončit AppLauncher");
        this._trayIcon.OpenRequested += this.OnTrayOpenRequested;
        this._trayIcon.ExitRequested += this.OnTrayExitRequested;

        AppDomain.CurrentDomain.ProcessExit += this.OnProcessExit;
    }

    private void OnProcessExit(object? sender, EventArgs eventArgs)
    {
        this.ReleaseTrayIcon();
    }

    private void ReleaseTrayIcon()
    {
        TrayIcon? trayIcon = this._trayIcon;

        if (trayIcon is null)
        {
            return;
        }

        this._trayIcon = null;
        trayIcon.Dispose();
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs eventArgs)
    {
        if (this._isExiting || this._trayIcon is null || !this._trayIcon.IsVisible)
        {
            return;
        }

        eventArgs.Cancel = true;
        sender.Hide();

        if (!this._hasAnnouncedBackground)
        {
            this._hasAnnouncedBackground = true;
            this._trayIcon.ShowNotice(
                "AppLauncher běží dál",
                "Spuštěné aplikace zůstávají zapnuté. Ukončíš je přes ikonu v oznamovací oblasti.");
        }
    }

    private void OnTrayOpenRequested(object? sender, EventArgs eventArgs)
    {
        if (this._appWindow is null)
        {
            return;
        }

        this._appWindow.Show(true);

        if (this._appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Restore();
        }

        TrayIcon.BringToFront(Microsoft.UI.Win32Interop.GetWindowFromWindowId(this._appWindow.Id));
    }

    private void OnTrayExitRequested(object? sender, EventArgs eventArgs)
    {
        this._isExiting = true;

        this._page?.Shutdown();
        this.ReleaseTrayIcon();

        Microsoft.UI.Xaml.Application.Current.Exit();
    }
#endif
}
