using System.IO;
using System.Text.Json;

namespace PassSecure2.App;

/// <summary>Preferências do app (%LOCALAPPDATA%\PassSecure2\settings.json). Nenhuma senha ou chave.</summary>
public sealed class AppSettings
{
    /// <summary>Ao trancar, fecha os programas que estiverem usando arquivos da pasta.</summary>
    public bool ForceCloseOnLock { get; set; } = true;

    /// <summary>Também fecha programas cujo TÍTULO da janela mostra o nome de um arquivo da pasta.
    /// Pega mais casos (Bloco de Notas via Arquivo > Abrir), mas pode fechar um programa por coincidência
    /// de nome; por isso vem desligado.</summary>
    public bool CloseByWindowTitle { get; set; }

    /// <summary>Já ligamos o "Iniciar com o Windows" na primeira vez? (Depois disso, vale o que o usuário escolher.)</summary>
    public bool AutoStartInitialized { get; set; }

    /// <summary>Idioma das telas: "en" (padrão), "pt" ou "es".</summary>
    public string Language { get; set; } = PassSecure2.Core.Localization.L.Default;

    private string _path = "";

    public static AppSettings Load(string directory)
    {
        var path = Path.Combine(directory, "settings.json");
        AppSettings? settings = null;
        try
        {
            if (File.Exists(path)) settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
        settings ??= new AppSettings();
        settings._path = path;
        return settings;
    }

    public void Save()
    {
        try { File.WriteAllText(_path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
