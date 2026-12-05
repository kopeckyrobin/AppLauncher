using System.Diagnostics;

namespace AppLauncher.Services;

/// <summary>
/// Aplikace spuštěná z Finderu nebo Docku dostane jen minimální PATH
/// (/usr/bin:/bin:/usr/sbin:/sbin), takže by nenašla dotnet ani git z Homebrew.
/// Při startu proto převezme PATH z přihlašovacího shellu uživatele a doplní
/// obvyklá umístění .NET SDK. Spouštěné procesy pak dědí stejné prostředí jako v Terminálu.
/// </summary>
public static class ShellEnvironment
{
    private const string Marker = "__APPLAUNCHER_PATH__";

    private static readonly TimeSpan ShellTimeout = TimeSpan.FromSeconds(5);

    public static void Initialize()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        List<string> entries = new();

        AddRange(entries, ReadLoginShellPath());
        AddRange(entries, Environment.GetEnvironmentVariable("PATH"));

        string? dotnetRoot = ResolveDotnetRoot(home, entries);
        if (dotnetRoot is not null)
        {
            Add(entries, dotnetRoot);

            if (String.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOTNET_ROOT")))
            {
                Environment.SetEnvironmentVariable("DOTNET_ROOT", dotnetRoot);
            }
        }

        Add(entries, Path.Combine(home, ".dotnet", "tools"));
        Add(entries, "/opt/homebrew/bin");
        Add(entries, "/usr/local/bin");
        Add(entries, "/usr/bin");
        Add(entries, "/bin");
        Add(entries, "/usr/sbin");
        Add(entries, "/sbin");

        Environment.SetEnvironmentVariable("PATH", String.Join(':', entries));
    }

    private static string? ResolveDotnetRoot(string home, List<string> pathEntries)
    {
        string? configured = Environment.GetEnvironmentVariable("DOTNET_ROOT");
        if (!String.IsNullOrEmpty(configured) && File.Exists(Path.Combine(configured, "dotnet")))
        {
            return configured;
        }

        foreach (string entry in pathEntries)
        {
            string candidate = Path.Combine(entry, "dotnet");
            if (File.Exists(candidate))
            {
                return Path.GetDirectoryName(ResolveLink(candidate));
            }
        }

        string[] knownRoots =
        {
            "/usr/local/share/dotnet",
            Path.Combine(home, ".dotnet"),
            "/opt/homebrew/share/dotnet",
            "/opt/homebrew/opt/dotnet/libexec",
            "/usr/local/opt/dotnet/libexec"
        };

        return knownRoots.FirstOrDefault(root => File.Exists(Path.Combine(root, "dotnet")));
    }

    private static string ResolveLink(string path)
    {
        try
        {
            FileSystemInfo? target = new FileInfo(path).ResolveLinkTarget(returnFinalTarget: true);
            return target?.FullName ?? path;
        }
        catch (IOException)
        {
            return path;
        }
    }

    private static string? ReadLoginShellPath()
    {
        string shell = Environment.GetEnvironmentVariable("SHELL") ?? "/bin/zsh";
        if (!File.Exists(shell))
        {
            shell = "/bin/zsh";
        }

        ProcessStartInfo startInfo = new()
        {
            FileName = shell,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        // -i -l: načte .zprofile i .zshrc, kam si uživatelé PATH obvykle přidávají.
        startInfo.ArgumentList.Add("-ilc");
        startInfo.ArgumentList.Add($"printf '{Marker}%s{Marker}' \"$PATH\"");

        try
        {
            using Process process = new() { StartInfo = startInfo };
            process.Start();
            process.StandardInput.Close();

            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(ShellTimeout))
            {
                process.Kill(entireProcessTree: true);
                return null;
            }

            string output = outputTask.GetAwaiter().GetResult();
            int start = output.IndexOf(Marker, StringComparison.Ordinal);
            int end = start < 0 ? -1 : output.IndexOf(Marker, start + Marker.Length, StringComparison.Ordinal);

            return end < 0 ? null : output.Substring(start + Marker.Length, end - start - Marker.Length);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    private static void AddRange(List<string> entries, string? path)
    {
        if (String.IsNullOrEmpty(path))
        {
            return;
        }

        foreach (string entry in path.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            Add(entries, entry);
        }
    }

    private static void Add(List<string> entries, string entry)
    {
        if (!entries.Contains(entry, StringComparer.Ordinal))
        {
            entries.Add(entry);
        }
    }
}
