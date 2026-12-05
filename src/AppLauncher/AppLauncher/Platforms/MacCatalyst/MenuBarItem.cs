using System.Runtime.InteropServices;
using Foundation;
using ObjCRuntime;

namespace AppLauncher;

/// <summary>
/// Ikona v horní liště (NSStatusItem) — obdoba tray ikony na Windows. Mac Catalyst nemá
/// AppKit API v bindingách, ale AppKit je v procesu načtený, takže se volá přes Objective-C runtime.
/// </summary>
[Register("ALMenuBarItem")]
public sealed class MenuBarItem : NSObject
{
    private const string ObjCLibrary = "/usr/lib/libobjc.dylib";

    // Řetězce předané AppKitu při stavbě menu drží naživu, aby je GC nemohl uvolnit dřív,
    // než si je AppKit zkopíruje.
    private static readonly List<NSString> KeepAlive = new();

    private readonly Func<string> _statusText;
    private readonly IntPtr _statusItem;
    private readonly IntPtr _statusLine;
    private IntPtr _mainWindow;

    public MenuBarItem(Func<string> statusText)
    {
        this._statusText = statusText;

        IntPtr statusBar = Send(Class.GetHandle("NSStatusBar"), "systemStatusBar");
        this._statusItem = SendDouble(statusBar, "statusItemWithLength:", -1.0);
        Send(this._statusItem, "retain");

        IntPtr button = Send(this._statusItem, "button");
        IntPtr image = SendPtrPtr(
            Class.GetHandle("NSImage"),
            "imageWithSystemSymbolName:accessibilityDescription:",
            Text("play.square"),
            Text("AppLauncher"));

        if (image != IntPtr.Zero)
        {
            SendBool(image, "setTemplate:", true);
            SendPtr(button, "setImage:", image);
        }
        else
        {
            SendPtr(button, "setTitle:", Text("▶"));
        }

        SendPtr(button, "setToolTip:", Text("AppLauncher"));

        IntPtr menu = SendPtr(Send(Class.GetHandle("NSMenu"), "alloc"), "initWithTitle:", Text(String.Empty));
        SendBool(menu, "setAutoenablesItems:", false);

        this._statusLine = this.AddItem(menu, statusText(), null);
        SendBool(this._statusLine, "setEnabled:", false);
        AddSeparator(menu);
        this.AddItem(menu, "Otevřít AppLauncher", "openApp:");
        this.AddItem(menu, "Zastavit vše", "stopAll:");
        AddSeparator(menu);
        this.AddItem(menu, "Ukončit AppLauncher", "quitApp:");

        SendPtr(menu, "setDelegate:", this.Handle);
        SendPtr(this._statusItem, "setMenu:", menu);

        // Aktivace aplikace (znovuspuštění z Finderu, Spotlightu, ⌘Tab) skryté okno zase ukáže.
        NSNotificationCenter.DefaultCenter.AddObserver(
            new NSString("NSApplicationDidBecomeActiveNotification"),
            _ => this.ApplicationActivated?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? StopAllRequested;

    public event EventHandler? QuitRequested;

    public event EventHandler? ApplicationActivated;

    /// <summary>True, když je hlavní okno skryté a AppLauncher žije jen v horní liště.</summary>
    public bool IsMainWindowHidden { get; private set; }

    /// <summary>
    /// Najde NSWindow hlavního okna a přesměruje jeho zavírací tlačítko na skrytí okna. Okno se tak
    /// nezničí (Mac Catalyst by jednoscénovou aplikaci ukončil a MAUI stránku do nového okna
    /// nepřepojí), jen se schová — stejně jako na Windows do oznamovací oblasti.
    /// </summary>
    public void AttachMainWindow()
    {
        if (this._mainWindow != IntPtr.Zero)
        {
            return;
        }

        IntPtr windows = Send(SharedApplication(), "windows");
        nuint count = objc_msgSend_nuint(windows, Selector.GetHandle("count"));

        for (nuint index = 0; index < count; index++)
        {
            IntPtr window = objc_msgSend_index(windows, Selector.GetHandle("objectAtIndex:"), index);

            // NSWindowStyleMaskTitled — ikona v liště ani pomocná okna titulek nemají.
            if ((objc_msgSend_nuint(window, Selector.GetHandle("styleMask")) & 1) == 0)
            {
                continue;
            }

            // NSWindowCloseButton = 0
            IntPtr closeButton = objc_msgSend_index(window, Selector.GetHandle("standardWindowButton:"), 0);
            if (closeButton == IntPtr.Zero)
            {
                continue;
            }

            SendPtr(closeButton, "setTarget:", this.Handle);
            SendPtr(closeButton, "setAction:", Selector.GetHandle("hideMainWindow:"));

            this._mainWindow = Send(window, "retain");
            return;
        }
    }

    public void HideMainWindow()
    {
        if (this._mainWindow == IntPtr.Zero)
        {
            return;
        }

        SendPtr(this._mainWindow, "orderOut:", IntPtr.Zero);
        this.IsMainWindowHidden = true;
        SetDockIconVisible(false);
    }

    /// <summary>Znovu zobrazí skryté hlavní okno. Vrací false, pokud okno ještě není připojené.</summary>
    public bool ShowMainWindow()
    {
        if (this._mainWindow == IntPtr.Zero)
        {
            return false;
        }

        SetDockIconVisible(true);
        this.IsMainWindowHidden = false;
        SendPtr(this._mainWindow, "makeKeyAndOrderFront:", IntPtr.Zero);
        ActivateApplication();
        return true;
    }

    [Export("hideMainWindow:")]
    public void HideMainWindow(NSObject sender)
    {
        this.HideMainWindow();
    }

    public static void ActivateApplication()
    {
        SendBool(SharedApplication(), "activateIgnoringOtherApps:", true);
    }

    /// <summary>
    /// Zobrazí nebo skryje ikonu v Docku (NSApplicationActivationPolicyRegular / Accessory).
    /// Bez okna žije AppLauncher jen v horní liště, stejně jako na Windows v oznamovací oblasti.
    /// </summary>
    public static void SetDockIconVisible(bool visible)
    {
        objc_msgSend_long(SharedApplication(), Selector.GetHandle("setActivationPolicy:"), visible ? 0 : 1);
    }

    [Export("menuWillOpen:")]
    public void MenuWillOpen(NSObject menu)
    {
        using NSString title = new(this._statusText());
        SendPtr(this._statusLine, "setTitle:", title.Handle);
    }

    [Export("openApp:")]
    public void OpenApp(NSObject sender)
    {
        this.OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    [Export("stopAll:")]
    public void StopAll(NSObject sender)
    {
        this.StopAllRequested?.Invoke(this, EventArgs.Empty);
    }

    [Export("quitApp:")]
    public void QuitApp(NSObject sender)
    {
        this.QuitRequested?.Invoke(this, EventArgs.Empty);
    }

    private IntPtr AddItem(IntPtr menu, string title, string? action)
    {
        IntPtr item = SendPtrPtrPtr(
            Send(Class.GetHandle("NSMenuItem"), "alloc"),
            "initWithTitle:action:keyEquivalent:",
            Text(title),
            action is null ? IntPtr.Zero : Selector.GetHandle(action),
            Text(String.Empty));

        if (action is not null)
        {
            SendPtr(item, "setTarget:", this.Handle);
        }

        SendPtr(menu, "addItem:", item);
        return item;
    }

    private static void AddSeparator(IntPtr menu)
    {
        SendPtr(menu, "addItem:", Send(Class.GetHandle("NSMenuItem"), "separatorItem"));
    }

    private static IntPtr SharedApplication()
    {
        return Send(Class.GetHandle("NSApplication"), "sharedApplication");
    }

    private static IntPtr Text(string value)
    {
        NSString text = new(value);
        KeepAlive.Add(text);
        return text.Handle;
    }

    private static IntPtr Send(IntPtr receiver, string selector)
    {
        return objc_msgSend(receiver, Selector.GetHandle(selector));
    }

    private static IntPtr SendPtr(IntPtr receiver, string selector, IntPtr argument)
    {
        return objc_msgSend_ptr(receiver, Selector.GetHandle(selector), argument);
    }

    private static IntPtr SendPtrPtr(IntPtr receiver, string selector, IntPtr first, IntPtr second)
    {
        return objc_msgSend_ptr_ptr(receiver, Selector.GetHandle(selector), first, second);
    }

    private static IntPtr SendPtrPtrPtr(IntPtr receiver, string selector, IntPtr first, IntPtr second, IntPtr third)
    {
        return objc_msgSend_ptr_ptr_ptr(receiver, Selector.GetHandle(selector), first, second, third);
    }

    private static IntPtr SendDouble(IntPtr receiver, string selector, double argument)
    {
        return objc_msgSend_double(receiver, Selector.GetHandle(selector), argument);
    }

    private static void SendBool(IntPtr receiver, string selector, bool argument)
    {
        objc_msgSend_bool(receiver, Selector.GetHandle(selector), argument);
    }

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend_ptr(IntPtr receiver, IntPtr selector, IntPtr argument);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend_ptr_ptr(IntPtr receiver, IntPtr selector, IntPtr first, IntPtr second);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend_ptr_ptr_ptr(IntPtr receiver, IntPtr selector, IntPtr first, IntPtr second, IntPtr third);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend_double(IntPtr receiver, IntPtr selector, double argument);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern nuint objc_msgSend_nuint(IntPtr receiver, IntPtr selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend_index(IntPtr receiver, IntPtr selector, nuint index);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool objc_msgSend_long(IntPtr receiver, IntPtr selector, nint argument);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_bool(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.I1)] bool argument);
}
