using System.Reflection;
using Velopack;

namespace AppLauncher.Services;

/// <summary>
/// Velopack rozpoznává macOS přes <c>RuntimeInformation.IsOSPlatform(OSPlatform.OSX)</c>,
/// což v Mac Catalyst runtime vrací false (platforma se hlásí jako MACCATALYST/IOS).
/// Bez úpravy by Velopack hodil PlatformNotSupportedException. Mac Catalyst aplikace je ale
/// běžný macOS .app bundle, takže stačí Velopacku říct, že běží na OSX.
/// </summary>
public static class VelopackBootstrap
{
    public static void Run()
    {
        try
        {
            ForceOsxRuntime();
            VelopackApp.Build().Run();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("Velopack se nepodařilo inicializovat: " + exception.Message);
        }
    }

    private static void ForceOsxRuntime()
    {
        if (VelopackRuntimeInfo.IsOSX)
        {
            return;
        }

        PropertyInfo? property = typeof(VelopackRuntimeInfo).GetProperty(
            nameof(VelopackRuntimeInfo.SystemOs),
            BindingFlags.Public | BindingFlags.Static);

        property?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { RuntimeOs.OSX });
    }
}
