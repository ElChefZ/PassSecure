using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using PassSecure2.Core.Audit;
using PassSecure2.Core.Identity;
using PassSecure2.Core.Protection;

namespace PassSecure2.App;

public partial class App : Application
{
    private const string MutexName = @"Local\PassSecure2.SingleInstance";
    private const string ShowSignalName = @"Local\PassSecure2.ShowMainWindow";

    private Mutex? _mutex;
    private EventWaitHandle? _showSignal;
    private TrayController? _tray;
    private MainWindow? _main;
    private bool _exiting;

    private void App_Startup(object sender, StartupEventArgs e)
    {
        // Só uma cópia rodando: a segunda apenas pede para a primeira mostrar a janela.
        _mutex = new Mutex(true, MutexName, out bool first);
        if (!first)
        {
            try { using var signal = EventWaitHandle.OpenExisting(ShowSignalName); signal.Set(); }
            catch (Exception) { }
            Shutdown(0);
            return;
        }

        try
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown; // fechar a janela só esconde; o app continua na bandeja

            // Identidade do aparelho: criada no primeiro uso e protegida pelo Windows (DPAPI). Invisível ao usuário.
            var store = IdentityStore.CreateDefault();
            var identity = store.LoadOrCreate();
            var audit = new AuditLog(store.Directory, identity);
            var service = new FolderProtectionService(identity, audit);
            var registry = new FolderRegistry(store.Directory);
            var settings = AppSettings.Load(store.Directory);

            var main = new MainWindow(service, audit, registry);
            MainWindow = main;
            var handle = new WindowInteropHelper(main).EnsureHandle(); // existe mesmo com a janela escondida: é ela que recebe o aviso de desligamento
            var tray = new TrayController(service, registry, settings, ShowMain, ExitApp);
            main.Tray = tray;
            main.Closing += (_, args) =>
            {
                if (_exiting) return;
                args.Cancel = true;
                main.Hide();
                tray.NotifyHidden();
            };
            _main = main;
            _tray = tray;

            var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
            _showSignal = showSignal;
            new Thread(() =>
            {
                while (true)
                {
                    showSignal.WaitOne();
                    Dispatcher.BeginInvoke(new Action(ShowMain));
                }
            }) { IsBackground = true }.Start();

            // Desligar / reiniciar / sair da conta: segura o Windows até as pastas abertas serem trancadas.
            SessionEnding += (_, _) =>
            {
                ShutdownBlockReasonCreate(handle, "Trancando as pastas protegidas...");
                try { tray.SealOpenFoldersNow(final: true); }
                finally { ShutdownBlockReasonDestroy(handle); }
            };
            // O app vai cair por um erro inesperado: tranca antes.
            DispatcherUnhandledException += (_, _) =>
            {
                try { tray.SealOpenFoldersNow(final: false); }
                catch (Exception) { }
            };

            if (!e.Args.Contains("--tray")) ShowMain();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Não foi possível iniciar o PassSecure:\n{ex.Message}", "PassSecure", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShutdownBlockReasonCreate(IntPtr hWnd, string pwszReason);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShutdownBlockReasonDestroy(IntPtr hWnd);

    private void ShowMain()
    {
        if (_main == null || _exiting) return;
        _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
        _main.RefreshFromOutside();
    }

    private void ExitApp()
    {
        _exiting = true;
        _tray?.Dispose();
        Shutdown(0);
    }
}
