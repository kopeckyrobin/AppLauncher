using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AppLauncher.Services;

/// <summary>
/// Ukončení procesu včetně všech potomků na macOS/Linuxu. Potomky dohledá přes <c>ps</c>
/// a pošle jim SIGKILL — stejně tvrdě jako Process.Kill na Windows.
/// </summary>
public static class ProcessTree
{
    private const int SignalKill = 9;

    [DllImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static extern int SendSignal(int pid, int signal);

    public static void Kill(int rootPid)
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using Process process = Process.GetProcessById(rootPid);
                process.Kill(entireProcessTree: true);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
            }

            return;
        }

        List<int> victims = CollectDescendants(rootPid);
        victims.Add(rootPid);

        foreach (int pid in victims)
        {
            SendSignal(pid, SignalKill);
        }
    }

    public static (int ParentPid, string Command)? Describe(int pid)
    {
        string? output = RunPs("-o", "ppid=,comm=", "-p", pid.ToString());
        if (String.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        string line = output.Trim();
        int separator = line.IndexOf(' ');
        if (separator < 0 || !Int32.TryParse(line.AsSpan(0, separator), out int parentPid))
        {
            return null;
        }

        return (parentPid, line.Substring(separator + 1).Trim());
    }

    private static List<int> CollectDescendants(int rootPid)
    {
        Dictionary<int, List<int>> children = new();
        string? output = RunPs("-axo", "pid=,ppid=");

        foreach (string line in (output ?? String.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && Int32.TryParse(parts[0], out int pid) && Int32.TryParse(parts[1], out int parentPid))
            {
                if (!children.TryGetValue(parentPid, out List<int>? list))
                {
                    list = new List<int>();
                    children[parentPid] = list;
                }

                list.Add(pid);
            }
        }

        // Nejhlubší potomci první, aby je rodič nestihl znovu spustit.
        List<int> result = new();
        Stack<int> pending = new();
        pending.Push(rootPid);

        while (pending.Count > 0)
        {
            int current = pending.Pop();
            if (!children.TryGetValue(current, out List<int>? list))
            {
                continue;
            }

            foreach (int child in list)
            {
                result.Add(child);
                pending.Push(child);
            }
        }

        result.Reverse();
        return result;
    }

    private static string? RunPs(params string[] arguments)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = "/bin/ps",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using Process process = Process.Start(startInfo)!;
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(2000);
            return output;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }
}
