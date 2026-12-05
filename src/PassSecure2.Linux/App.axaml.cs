using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using PassSecure2.Core.Audit;
using PassSecure2.Core.Identity;
using PassSecure2.Core.Protection;

namespace PassSecure2.Linux;

public partial class App : Application
{
    /// <summary>Pedido da linha de comando: "show", "tray", "open\t&lt;pasta&gt;" ou "lock\t&lt;pasta&gt;".</summary>
    internal static string StartupRequest = "show";

    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private MainWindow? _main;
    private TrayController? _tray;
    private PosixSignalRegistration? _sigterm;
    private bool _exiting;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            try { Start(); }
            catch (Exception ex)
            {
                Console.Error.WriteLine("PassSecure: " + ex);
                Notifier.Show($"Não foi possível iniciar o PassSecure: {ex.Message}", true);
                desktop.Shutdown(1);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void Start()
    {
        // Identidade do aparelho: criada no primeiro uso e guardada no chaveiro do sistema. Invisível ao usuário.
        Program.Trace("identidade...");
        var store = IdentityStore.CreateDefault();
        var identity = store.LoadOrCreate();
        var audit = new AuditLog(store.Directory, identity);
        var service = new FolderProtectionService(identity, audit);
        var registry = new FolderRegistry(store.Directory);
        var settings = AppSettings.Load(store.Directory);

        Program.Trace("janela principal...");
        var main = new MainWindow(service, audit, registry);
        Program.Trace("bandeja...");
        var tray = new TrayController(service, registry, settings, ShowMain, ExitAsync);
        main.Tray = tray;
        main.Closing += (_, e) =>
        {
            if (_exiting) return;
            e.Cancel = true; // fechar a janela só esconde; o app continua na bandeja
            main.Hide();
        };
        _main = main;
        _tray = tray;

        InstanceChannel.Listen(message => Dispatcher.UIThread.Post(() => Handle(message)));

        // O sistema pediu para o app encerrar (logout, systemctl, kill): tranca antes de sair.
        _sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
        {
            context.Cancel = true;
            Dispatcher.UIThread.Post(async () => await ShutdownNowAsync());
        });

        Program.Trace("pronto; tratando pedido");
        Handle(StartupRequest);
    }

    private void Handle(string message)
    {
        if (_main == null || _tray == null) return;
        var parts = message.Split('\t', 2);
        switch (parts[0])
        {
            case "tray":
                break;
            case "open" when parts.Length == 2 && Directory.Exists(parts[1]):
                _ = _tray.OpenFolderAsync(parts[1], _main.IsVisible ? _main : null);
                break;
            case "lock" when parts.Length == 2:
                _tray.LockNow(parts[1]);
                break;
            default:
                ShowMain();
                break;
        }
    }

    private void ShowMain()
    {
        if (_main == null || _exiting) return;
        Program.Trace("mostrando janela");
        _main.Show();
        Program.Trace($"janela visível={_main.IsVisible}");
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
        _main.RefreshFromOutside();
    }

    private Task ExitAsync()
    {
        _exiting = true;
        _tray?.Dispose();
        _sigterm?.Dispose();
        InstanceChannel.Close();
        _desktop?.Shutdown(0);
        return Task.CompletedTask;
    }

    private async Task ShutdownNowAsync()
    {
        try { _tray?.SealOpenFoldersNow(final: true); } catch (Exception) { }
        await ExitAsync();
    }
}
