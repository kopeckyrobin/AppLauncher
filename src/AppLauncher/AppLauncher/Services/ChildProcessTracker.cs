using System.Diagnostics;
using System.Text.Json;

namespace AppLauncher.Services;

/// <summary>
/// Náhrada Windows job objectu pro macOS: eviduje procesy spuštěné AppLauncherem,
/// umí je při ukončení (⌘Q, SIGTERM…) zabít a jejich PID ukládá na disk, aby po pádu
/// AppLauncheru šly při dalším startu dočistit osiřelé procesy.
/// </summary>
public static class ChildProcessTracker
{
    private static readonly object Gate = new();
    private static readonly Dictionary<int, string> Running = new();

    private static bool IsActive
    {
        get { return !OperatingSystem.IsWindows(); }
    }

    private static string FilePath
    {
        get { return Path.Combine(AppStateStore.SettingsDirectory, "children.json"); }
    }

    public static void Track(Process process, string fileName)
    {
        if (!IsActive)
        {
            return;
        }

        lock (Gate)
        {
            Running[process.Id] = Path.GetFileName(fileName);
            Save();
        }
    }

    public static void Untrack(int pid)
    {
        if (!IsActive)
        {
            return;
        }

        lock (Gate)
        {
            if (Running.Remove(pid))
            {
                Save();
            }
        }
    }

    public static void KillAll()
    {
        if (!IsActive)
        {
            return;
        }

        int[] pids;
        lock (Gate)
        {
            pids = Running.Keys.ToArray();
            Running.Clear();
            Save();
        }

        foreach (int pid in pids)
        {
            ProcessTree.Kill(pid);
        }
    }

    public static void CleanupOrphans()
    {
        if (!IsActive)
        {
            return;
        }

        Dictionary<int, string>? recorded;
        try
        {
            if (!File.Exists(FilePath))
            {
                return;
            }

            recorded = JsonSerializer.Deserialize<Dictionary<int, string>>(File.ReadAllText(FilePath));
            File.Delete(FilePath);
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (KeyValuePair<int, string> entry in recorded ?? new Dictionary<int, string>())
        {
            // Zabít jen proces, který opravdu osiřel (rodič launchd) a odpovídá názvem —
            // PID mezitím mohl dostat úplně jiný proces.
            (int ParentPid, string Command)? description = ProcessTree.Describe(entry.Key);
            if (description is { ParentPid: 1 } found &&
                String.Equals(Path.GetFileName(found.Command), entry.Value, StringComparison.Ordinal))
            {
                ProcessTree.Kill(entry.Key);
            }
        }
    }

    private static void Save()
    {
        try
        {
            if (Running.Count == 0)
            {
                File.Delete(FilePath);
                return;
            }

            File.WriteAllText(FilePath, JsonSerializer.Serialize(Running));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
