using System.Text.Json;

namespace PassSecure2.Linux;

/// <summary>
/// Quais pastas estão abertas nas janelas (e abas) do Nautilus. O Nautilus publica isso no barramento da sessão,
/// na propriedade OpenWindowsWithLocations da interface org.freedesktop.FileManager1. Lido com o busctl (systemd).
/// </summary>
internal static class NautilusWindows
{
    /// <param name="Known">false = não deu para saber (gerenciador de arquivos diferente, erro): não tirar conclusões.</param>
    public readonly record struct Snapshot(bool Known, IReadOnlyList<string> Paths);

    private static readonly string[] HasOwnerArgs =
        ["--user", "call", "org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameHasOwner", "s", "org.freedesktop.FileManager1"];

    private static readonly string[] LocationsArgs =
        ["--user", "--auto-start=no", "--json=short", "get-property", "org.freedesktop.FileManager1",
         "/org/freedesktop/FileManager1", "org.freedesktop.FileManager1", "OpenWindowsWithLocations"];

    public static Snapshot Query()
    {
        // Ninguém dono do nome = o Nautilus não está rodando = nenhuma janela aberta.
        var owner = SystemTools.Run("busctl", HasOwnerArgs, 3000);
        if (owner.ExitCode != 0) return new Snapshot(false, []);
        if (owner.Output.Trim().EndsWith("false", StringComparison.Ordinal)) return new Snapshot(true, []);

        var result = SystemTools.Run("busctl", LocationsArgs, 3000);
        if (result.ExitCode != 0) return new Snapshot(false, []);
        try
        {
            var paths = new List<string>();
            using var doc = JsonDocument.Parse(result.Output);
            Collect(doc.RootElement, paths);
            return new Snapshot(true, paths);
        }
        catch (JsonException) { return new Snapshot(false, []); }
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
