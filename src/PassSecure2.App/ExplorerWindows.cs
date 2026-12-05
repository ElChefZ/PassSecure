namespace PassSecure2.App;

/// <summary>Janelas (e abas) do Explorador de Arquivos abertas agora, via Shell.Application do Windows.
/// Deve ser usado na thread da interface.</summary>
internal static class ExplorerWindows
{
    private static object? _shell;

    /// <summary>Lista (janela, pasta mostrada) de todas as janelas que estão numa pasta do disco.</summary>
    public static List<(object Window, string Path)> Snapshot()
    {
        var result = new List<(object Window, string Path)>();
        try
        {
            if (_shell == null)
            {
                var type = Type.GetTypeFromProgID("Shell.Application");
                if (type == null) return result;
                _shell = Activator.CreateInstance(type);
                if (_shell == null) return result;
            }
            dynamic windows = ((dynamic)_shell).Windows();
            int count = windows.Count;
            for (int i = 0; i < count; i++)
            {
                try
                {
                    dynamic? window = windows.Item(i);
                    if (window == null) continue;
                    string? url = window.LocationURL;
                    if (string.IsNullOrEmpty(url) || !url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) continue;
                    result.Add(((object)window, new Uri(url).LocalPath));
                }
                catch (Exception) { /* a janela fechou no meio da leitura */ }
            }
        }
        catch (Exception) { _shell = null; }
        return result;
    }

    public static bool Navigate(object window, string path)
    {
        try { ((dynamic)window).Navigate(path); return true; }
        catch (Exception) { return false; }
    }

    public static void Close(object window)
    {
        try { ((dynamic)window).Quit(); }
        catch (Exception) { }
    }
}
