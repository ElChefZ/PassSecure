using PassSecure2.Core.Localization;
namespace PassSecure2.Linux;

/// <summary>
/// "Iniciar com o sistema" no Omarchy: uma linha em ~/.config/hypr/autostart.lua, o arquivo de inicialização
/// do usuário (o.launch_on_start). A linha leva uma marca para o app achar e remover depois.
/// </summary>
internal static class AutoStart
{
    private const string Marker = "-- PassSecure: iniciar com o sistema";

    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "hypr", "autostart.lua");

    public static bool IsEnabled
    {
        get
        {
            try { return File.Exists(FilePath) && File.ReadAllText(FilePath).Contains(Marker, StringComparison.Ordinal); }
            catch (Exception) { return false; }
        }
    }

    /// <exception cref="IOException">Arquivo do Omarchy ausente ou sem permissão.</exception>
    public static void Set(bool enabled)
    {
        if (!File.Exists(FilePath)) throw new IOException(L.T("Não achei ~/.config/hypr/autostart.lua (é uma instalação do Omarchy?)."));
        var lines = File.ReadAllLines(FilePath).Where(l => !l.Contains(Marker, StringComparison.Ordinal)).ToList();
        if (enabled)
        {
            var exe = Environment.ProcessPath ?? throw new IOException(L.T("Caminho do programa desconhecido."));
            var luaString = exe.Replace("\\", "\\\\").Replace("\"", "\\\"");
            lines.Add($"o.launch_on_start(o.shell_quote(\"{luaString}\") .. \" --tray\") {Marker}");
        }
        File.WriteAllLines(FilePath, lines);
    }
}
