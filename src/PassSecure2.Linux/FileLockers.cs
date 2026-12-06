using System.Runtime.InteropServices;
using System.Text.Json;

namespace PassSecure2.Linux;

/// <summary>
/// Descobre quais programas estão com arquivos da pasta abertos e os fecha, para a pasta poder ser trancada.
/// Sinais: (1) o programa tem o arquivo aberto (/proc/PID/fd); (2) foi iniciado com um caminho da pasta
/// (/proc/PID/cmdline, ex.: duplo clique no Nautilus); (3) opcional, o título da janela no Hyprland mostra
/// o nome de um arquivo da pasta. Primeiro pede para fechar (SIGTERM); quem não fechar no prazo é encerrado
/// (SIGKILL) e o que não foi salvo se perde. Nunca toca no Nautilus, no Folio, no Hyprland, na barra, no sistema nem no próprio app.
/// </summary>
internal static class FileLockers
{
    [DllImport("libc", SetLastError = true)]
    private static extern int kill(int pid, int sig);
    private const int SigTerm = 15, SigKill = 9;

    // Nunca fechar.
    private static readonly HashSet<string> Untouchable = new(StringComparer.Ordinal)
    {
        "nautilus", "folio", "Hyprland", "hyprland", "quickshell", "qs", "systemd", "dbus-daemon", "dbus-broker", "dbus-broker-launch",
        "gvfsd", "gvfsd-fuse", "gvfsd-metadata", "gvfs-udisks2-volume-monitor", "xdg-desktop-portal",
        "xdg-desktop-portal-gtk", "xdg-desktop-portal-hyprland", "xdg-document-portal", "sddm", "uwsm", "uwsm-app",
        "PassSecure", "passsecure", "pipewire", "wireplumber", "gnome-keyring-daemon", "polkitd", "hypridle", "hyprlock",
    };

    // Terminais e shells: não fechar só porque o caminho aparece na linha de comando (ex.: terminal aberto na pasta).
    private static readonly HashSet<string> Shells = new(StringComparer.Ordinal)
    {
        "bash", "zsh", "fish", "sh", "dash", "alacritty", "foot", "kitty", "ghostty", "tmux", "herdr",
    };

    /// <returns>Nomes dos programas fechados.</returns>
    public static IReadOnlyList<string> CloseProgramsUsing(string folder, IReadOnlyList<string> files, TimeSpan grace, bool byTitle)
    {
        var prefix = folder.TrimEnd('/') + "/";
        var fileSet = new HashSet<string>(files, StringComparer.Ordinal);
        var titlePids = byTitle ? PidsByWindowTitle(files) : new HashSet<int>();
        var targets = new List<(int Pid, string Name)>();

        foreach (var dir in SafeEnumerate("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(dir), out int pid) || pid <= 1 || pid == Environment.ProcessId) continue;
            var name = ProcessName(pid);
            if (name.Length == 0 || Untouchable.Contains(name)) continue;

            bool match = false;
            foreach (var fd in SafeEnumerate($"/proc/{pid}/fd"))
            {
                string? target = null;
                try { target = new FileInfo(fd).LinkTarget; } catch (Exception) { }
                if (target != null && (fileSet.Contains(target) || target.StartsWith(prefix, StringComparison.Ordinal))) { match = true; break; }
            }
            if (!match && !Shells.Contains(name))
            {
                try
                {
                    var args = File.ReadAllText($"/proc/{pid}/cmdline").Split('\0', StringSplitOptions.RemoveEmptyEntries);
                    match = args.Skip(1).Any(a => a.StartsWith(prefix, StringComparison.Ordinal) || a.StartsWith("file://" + prefix, StringComparison.Ordinal));
                }
                catch (Exception) { }
            }
            if (!match && titlePids.Contains(pid)) match = true;
            if (match) targets.Add((pid, name));
        }
        if (targets.Count == 0) return [];

        if (grace > TimeSpan.Zero)
        {
            foreach (var t in targets) kill(t.Pid, SigTerm);
            var deadline = DateTime.UtcNow + grace;
            while (DateTime.UtcNow < deadline && targets.Any(t => IsAlive(t.Pid))) Thread.Sleep(200);
        }
        var closed = new List<string>();
        foreach (var t in targets)
        {
            if (IsAlive(t.Pid) && kill(t.Pid, SigKill) != 0) continue; // sem permissão (processo de outro usuário)
            closed.Add(t.Name);
        }
        Thread.Sleep(300); // dá tempo de o sistema liberar os arquivos
        return closed;
    }

    private static bool IsAlive(int pid) => kill(pid, 0) == 0;

    private static string ProcessName(int pid)
    {
        try
        {
            var exe = new FileInfo($"/proc/{pid}/exe").LinkTarget;
            if (!string.IsNullOrEmpty(exe)) return Path.GetFileName(exe.Replace(" (deleted)", ""));
        }
        catch (Exception) { }
        try { return File.ReadAllText($"/proc/{pid}/comm").Trim(); }
        catch (Exception) { return ""; }
    }

    private static IEnumerable<string> SafeEnumerate(string dir)
    {
        try { return Directory.EnumerateFileSystemEntries(dir).ToList(); }
        catch (Exception) { return []; }
    }

    /// <summary>Janelas do Hyprland cujo título mostra o nome de um arquivo da pasta.</summary>
    private static HashSet<int> PidsByWindowTitle(IReadOnlyList<string> files)
    {
        var pids = new HashSet<int>();
        var names = files.Select(f => Path.GetFileName(f)).OfType<string>()
            .Where(n => n.Length >= 5 && n.Contains('.')).Distinct(StringComparer.Ordinal).ToList();
        if (names.Count == 0) return pids;
        var result = SystemTools.Run("hyprctl", ["clients", "-j"], 3000);
        if (result.ExitCode != 0) return pids;
        try
        {
            using var doc = JsonDocument.Parse(result.Output);
            foreach (var client in doc.RootElement.EnumerateArray())
            {
                var title = client.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                if (client.TryGetProperty("pid", out var p) && p.TryGetInt32(out int pid) &&
                    names.Any(n => title.Contains(n, StringComparison.Ordinal)))
                    pids.Add(pid);
            }
        }
        catch (Exception) { }
        return pids;
    }
}
