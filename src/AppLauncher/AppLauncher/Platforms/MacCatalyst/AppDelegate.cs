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

    public override void WillTerminate(UIApplication application)
    {
        (Microsoft.Maui.Controls.Application.Current as App)?.Shutdown();
        AppLauncher.Services.ChildProcessTracker.KillAll();
        base.WillTerminate(application);
    }
}
