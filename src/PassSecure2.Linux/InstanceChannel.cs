using System.Net.Sockets;
using System.Text;

namespace PassSecure2.Linux;

/// <summary>
/// Canal entre cópias do app por um socket Unix na pasta de execução do usuário ($XDG_RUNTIME_DIR, só ele acessa).
/// Mensagens: "show", "tray", "open\t&lt;pasta&gt;", "lock\t&lt;pasta&gt;" (a extensão do Nautilus usa as duas últimas).
/// </summary>
internal static class InstanceChannel
{
    private static Socket? _server;

    private static string SocketPath
    {
        get
        {
            var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            var dir = !string.IsNullOrEmpty(runtime) && Directory.Exists(runtime)
                ? runtime
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PassSecure2");
            if (dir == runtime) Directory.CreateDirectory(dir);
            else Directory.CreateDirectory(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); // só o usuário
            return Path.Combine(dir, "passsecure.sock");
        }
    }

    public static string Describe(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--tray") return "tray";
            if ((args[i] == "--open" || args[i] == "--lock") && i + 1 < args.Length)
                return (args[i] == "--open" ? "open\t" : "lock\t") + Path.GetFullPath(args[i + 1]);
        }
        return "show";
    }

    public static bool TrySendToRunning(string message)
    {
        var path = SocketPath;
        if (!File.Exists(path)) return false;
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Connect(new UnixDomainSocketEndPoint(path));
            socket.Send(Encoding.UTF8.GetBytes(message));
            return true;
        }
        catch (SocketException)
        {
            // Sobra de uma execução que caiu: ninguém escutando.
            try { File.Delete(path); } catch (Exception) { }
            return false;
        }
    }

    /// <summary>Passa a escutar pedidos de outras cópias. <paramref name="onMessage"/> roda numa thread de fundo.</summary>
    public static void Listen(Action<string> onMessage)
    {
        var path = SocketPath;
        try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { }
        var server = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        server.Bind(new UnixDomainSocketEndPoint(path));
        try { File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch (Exception) { }
        server.Listen(4);
        _server = server;
        new Thread(() =>
        {
            var buffer = new byte[8192];
            while (true)
            {
                Socket client;
                try { client = server.Accept(); }
                catch (Exception) { return; }
                try
                {
                    using (client)
                    {
                        int n = client.Receive(buffer);
                        if (n > 0) onMessage(Encoding.UTF8.GetString(buffer, 0, n));
                    }
                }
                catch (Exception) { }
            }
        }) { IsBackground = true, Name = "PassSecure instance channel" }.Start();
    }

    public static void Close()
    {
        try { _server?.Dispose(); } catch (Exception) { }
        try { File.Delete(SocketPath); } catch (Exception) { }
    }
}
