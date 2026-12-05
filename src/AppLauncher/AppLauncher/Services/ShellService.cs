using System.Diagnostics;

namespace AppLauncher.Services;

public static class ShellService
{
    public static void OpenFolder(string directoryPath)
    {
        if (!Directory.Exists(directoryPath))
        {
            return;
        }

        if (IsMac)
        {
            StartOpen(directoryPath);
            return;
        }

        Start(new ProcessStartInfo
        {
            FileName = directoryPath,
            UseShellExecute = true
        });
    }

    public static void OpenTerminal(string directoryPath)
    {
        if (!Directory.Exists(directoryPath))
        {
            return;
        }

        if (IsMac)
        {
            StartOpen("-a", "Terminal", directoryPath);
            return;
        }

        bool started = Start(new ProcessStartInfo
        {
            FileName = "pwsh.exe",
            WorkingDirectory = directoryPath,
            UseShellExecute = true
        });

        if (started)
        {
            return;
        }

        Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            WorkingDirectory = directoryPath,
            UseShellExecute = true
        });
    }

    private static bool IsMac
    {
        get { return OperatingSystem.IsMacOS() || OperatingSystem.IsMacCatalyst(); }
    }

    private static bool StartOpen(params string[] arguments)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = "/usr/bin/open",
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return Start(startInfo);
    }

    private static bool Start(ProcessStartInfo startInfo)
    {
        try
        {
            Process? process = Process.Start(startInfo);
            process?.Dispose();
            return true;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            return false;
        }
    }
}
