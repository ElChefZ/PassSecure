using Avalonia;
using Avalonia.Controls;

namespace PassSecure2.Linux;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Só uma cópia rodando: a segunda entrega o pedido (mostrar / abrir pasta / trancar) para a primeira e sai.
        var request = InstanceChannel.Describe(args);
        Trace($"pedido: {request}");
        if (InstanceChannel.TrySendToRunning(request)) return 0;
        Trace("nenhuma cópia rodando; iniciando");
        App.StartupRequest = request;
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    /// <summary>PASSSECURE_DEBUG=1: escreve no terminal os passos da inicialização e os avisos do Avalonia.</summary>
    internal static readonly bool Debug = Environment.GetEnvironmentVariable("PASSSECURE_DEBUG") == "1";

    internal static void Trace(string message)
    {
        if (Debug) Console.Error.WriteLine($"[PassSecure {DateTime.Now:HH:mm:ss.fff}] {message}");
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>().UsePlatformDetect();
        return Debug
            ? builder.LogToTextWriter(Console.Error, Avalonia.Logging.LogEventLevel.Information)
            : builder.LogToTrace();
    }
}
