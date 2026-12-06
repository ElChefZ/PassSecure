using System.Text.Json;

namespace PassSecure2.Linux;

/// <summary>
/// Quais pastas estão abertas nas janelas do gerenciador de arquivos.
///  • Nautilus: publica isso no barramento da sessão, na propriedade OpenWindowsWithLocations da interface
///    org.freedesktop.FileManager1. Lido com o busctl (systemd), pelo nome org.gnome.Nautilus: o nome
///    org.freedesktop.FileManager1 pode pertencer ao Folio, que não tem essa propriedade.
///  • Folio (gerenciador padrão do Omarchy): cada janela é um processo que muda o diretório de trabalho para a
///    pasta que está mostrando; lido em /proc/PID/cwd. O seletor de arquivos ("folio chooser") fica de fora.
/// </summary>
internal static class NautilusWindows
{
    /// <param name="Known">false = não deu para saber (gerenciador de arquivos diferente, erro): não tirar conclusões.</param>
    public readonly record struct Snapshot(bool Known, IReadOnlyList<string> Paths);

    private static readonly string[] HasOwnerArgs =
        ["--user", "call", "org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameHasOwner", "s", "org.gnome.Nautilus"];

    private static readonly string[] LocationsArgs =
        ["--user", "--auto-start=no", "--json=short", "get-property", "org.gnome.Nautilus",
         "/org/freedesktop/FileManager1", "org.freedesktop.FileManager1", "OpenWindowsWithLocations"];

    public static Snapshot Query()
    {
        var paths = FolioPaths();

        // Ninguém dono do nome = o Nautilus não está rodando = nenhuma janela dele aberta.
        var owner = SystemTools.Run("busctl", HasOwnerArgs, 3000);
        if (owner.ExitCode != 0) return new Snapshot(false, paths);
        if (owner.Output.Trim().EndsWith("false", StringComparison.Ordinal)) return new Snapshot(true, paths);

        var result = SystemTools.Run("busctl", LocationsArgs, 3000);
        if (result.ExitCode != 0) return new Snapshot(false, paths);
        try
        {
            using var doc = JsonDocument.Parse(result.Output);
            Collect(doc.RootElement, paths);
            return new Snapshot(true, paths);
        }
        catch (JsonException) { return new Snapshot(false, paths); }
    }

    /// <summary>Pastas mostradas pelas janelas do Folio (diretório de trabalho de cada processo "folio").</summary>
    private static List<string> FolioPaths()
    {
        var paths = new List<string>();
        IEnumerable<string> dirs;
        try { dirs = Directory.EnumerateDirectories("/proc"); } catch (Exception) { return paths; }
        foreach (var dir in dirs)
        {
            if (!int.TryParse(Path.GetFileName(dir), out _)) continue;
            try
            {
                if (File.ReadAllText(Path.Combine(dir, "comm")).Trim() != "folio") continue;
                var args = File.ReadAllText(Path.Combine(dir, "cmdline")).Split('\0', StringSplitOptions.RemoveEmptyEntries);
                if (args.Length > 1 && args[1] == "chooser") continue; // seletor de arquivos dos outros apps
                var cwd = new DirectoryInfo(Path.Combine(dir, "cwd")).LinkTarget;
                if (!string.IsNullOrEmpty(cwd) && cwd.StartsWith('/')) paths.Add(cwd);
            }
            catch (Exception) { } // processo terminou ou é de outro usuário
        }
        return paths;
    }

    private static void Collect(JsonElement element, List<string> paths)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject()) Collect(property.Value, paths);
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray()) Collect(item, paths);
                break;
            case JsonValueKind.String:
                var text = element.GetString();
                if (text != null && text.StartsWith("file://", StringComparison.Ordinal) &&
                    Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.IsFile)
                    paths.Add(uri.LocalPath);
                break;
        }
    }
}
