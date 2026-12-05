using Foundation;
using UIKit;

namespace AppLauncher;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp()
    {
        return MauiProgram.CreateMauiApp();
    }

    public override void BuildMenu(IUIMenuBuilder builder)
    {
        base.BuildMenu(builder);

        if (builder.System != UIMenuSystem.MainSystem)
        {
            return;
        }

        // ⌘W okno jen skryje (stejně jako červené tlačítko) — zavřením by Mac Catalyst
        // ukončil celou aplikaci i se spuštěnými projekty.
        builder.ReplaceMenu(
            "com.apple.menu.close",
            UIMenu.Create(
                String.Empty,
                null,
                UIMenuIdentifier.None,
                UIMenuOptions.DisplayInline,
                new UIMenuElement[]
                {
                    UIKeyCommand.Create(
                        new NSString("Zavřít okno"),
                        null,
                        new ObjCRuntime.Selector("hideMainWindow:"),
                        "w",
                        UIKeyModifierFlags.Command,
                        null!)
                }));
    }

    [Export("hideMainWindow:")]
    public void HideMainWindow(NSObject sender)
    {
        (Microsoft.Maui.Controls.Application.Current as App)?.HideMainWindow();
    }

    public override void WillTerminate(UIApplication application)
    {
        (Microsoft.Maui.Controls.Application.Current as App)?.Shutdown();
        AppLauncher.Services.ChildProcessTracker.KillAll();
        base.WillTerminate(application);
    }
}
