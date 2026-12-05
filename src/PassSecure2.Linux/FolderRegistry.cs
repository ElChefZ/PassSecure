using System.Text.Json;

namespace PassSecure2.Linux;

/// <summary>Lista das pastas protegidas que o app vigia (~/.local/share/PassSecure2/folders.json).
/// Guarda só os caminhos; nenhuma senha ou chave. No Linux os nomes diferenciam maiúsculas.</summary>
public sealed class FolderRegistry
{
    private readonly string _path;
    private readonly List<string> _folders = [];

    public FolderRegistry(string directory)
    {
        Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, "folders.json");
        try
        {
            if (File.Exists(_path))
                _folders.AddRange(JsonSerializer.Deserialize<List<string>>(File.ReadAllText(_path)) ?? []);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
    }

    public IReadOnlyList<string> All() => _folders.ToArray();

    public void Add(string folder)
    {
        var full = Normalize(folder);
        if (_folders.Contains(full, StringComparer.Ordinal)) return;
        _folders.Add(full);
        Save();
    }

    public void Remove(string folder)
    {
        var full = Normalize(folder);
        if (_folders.RemoveAll(f => string.Equals(f, full, StringComparison.Ordinal)) > 0) Save();
    }

    public static string Normalize(string folder)
    {
        var full = Path.GetFullPath(folder);
        return full.Length > 1 ? full.TrimEnd('/') : full;
    }

    /// <summary>O caminho é a própria pasta ou está dentro dela?</summary>
    public static bool IsSameOrUnder(string path, string folder)
    {
        try
        {
            var p = Normalize(path);
            var f = Normalize(folder);
            return string.Equals(p, f, StringComparison.Ordinal) || p.StartsWith(f + "/", StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException) { return false; }
    }

    private void Save()
    {
        try { File.WriteAllText(_path, JsonSerializer.Serialize(_folders, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
