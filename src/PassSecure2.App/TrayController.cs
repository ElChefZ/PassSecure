using PassSecure2.Core.Localization;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using Microsoft.Win32;
using PassSecure2.Core.Protection;
using WinForms = System.Windows.Forms;

namespace PassSecure2.App;

/// <summary>
/// Fica na bandeja do Windows e cuida das pastas protegidas:
///  • alguém abre a pasta no Explorador → tira a janela da pasta e pede a senha;
///  • senha certa → abre tudo e mostra a pasta;
///  • a janela da pasta fecha (ou sai dela) → tranca tudo de novo, sem senha;
///  • arquivo novo cai numa pasta trancada → é protegido sozinho.
/// Nenhuma senha ou chave secreta fica guardada aqui: trancar usa só a chave pública da pasta.
/// </summary>
public sealed class TrayController : IDisposable
{
    private sealed class Session
    {
        public DateTime OpenedAtUtc = DateTime.UtcNow;
        public bool SeenWindow;
        public int Misses;
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "PassSecure2";
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan OpenGrace = TimeSpan.FromSeconds(20);   // tempo para a janela da pasta aparecer
    private static readonly TimeSpan NewFileAge = TimeSpan.FromSeconds(3);   // espera a cópia terminar
    private const int SealEveryTicks = 6;                                    // ~4 s
    private const int MissesToClose = 2;
    private static readonly TimeSpan ForceGrace = TimeSpan.FromSeconds(4);   // tempo para o programa fechar sozinho antes de ser encerrado

    private readonly FolderProtectionService _service;
    private readonly FolderRegistry _registry;
    private readonly AppSettings _settings;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly Action _showMainWindow;
    private readonly Action _exit;
    private readonly WinForms.NotifyIcon _icon;
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<string, Session> _open = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _snoozeUntilUtc = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _warned = new(StringComparer.OrdinalIgnoreCase);
    private bool _prompting;
    private bool _hiddenNoticeShown;
    private int _tick;

    /// <summary>Uma pasta abriu, trancou ou teve arquivos protegidos (para a tela principal se atualizar).</summary>
    public event Action? StateChanged;

    public TrayController(FolderProtectionService service, FolderRegistry registry, AppSettings settings, Action showMainWindow, Action exit)
    {
        _service = service;
        _registry = registry;
        _settings = settings;
        _showMainWindow = showMainWindow;
        _exit = exit;
        WinForms.WindowsFormsSynchronizationContext.AutoInstall = false; // quem manda na thread é o WPF

        // Se o PC desligar de repente com uma pasta aberta, ela só é trancada quando o app voltar a rodar:
        // por isso ele passa a iniciar junto com o Windows (dá para desligar no menu).
        if (!_settings.AutoStartInitialized)
        {
            try { AutoStart = true; }
            catch (Exception) { }
            _settings.AutoStartInitialized = true;
            _settings.Save();
        }

        _icon = new WinForms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = L.T("PassSecure - vigiando as pastas protegidas"),
            ContextMenuStrip = BuildMenu(),
            Visible = true,
        };
        L.Changed += OnLanguageChanged;
        _icon.DoubleClick += (_, _) => _showMainWindow();

        _timer = new DispatcherTimer { Interval = PollInterval };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        // O PC vai dormir/hibernar: tranca na hora, antes de apagar.
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        // O Windows está desligando, reiniciando ou saindo da conta.
        SystemEvents.SessionEnding += OnSessionEnding;

        // Ao iniciar, nenhuma pasta está aberta: se sobrou arquivo aberto (PC desligou de repente,
        // o app foi encerrado), tranca imediatamente.
        foreach (var folder in _registry.All())
            if (Directory.Exists(folder) && _service.IsProtected(folder))
                _ = SealAsync(folder, TimeSpan.Zero, closing: true);
    }

    /// <summary>Menu da bandeja no idioma atual (refeito quando o idioma muda).</summary>
    private WinForms.ContextMenuStrip BuildMenu()
    {
        var autoStartItem = new WinForms.ToolStripMenuItem(L.T("Iniciar com o Windows")) { CheckOnClick = true, Checked = AutoStart };
        autoStartItem.Click += (_, _) =>
        {
            try { AutoStart = autoStartItem.Checked; }
            catch (Exception ex) { autoStartItem.Checked = AutoStart; Balloon(L.T("Não foi possível alterar: ") + ex.Message, true); }
        };

        var forceItem = new WinForms.ToolStripMenuItem(L.T("Ao trancar, fechar programas que estiverem usando os arquivos"))
            { CheckOnClick = true, Checked = _settings.ForceCloseOnLock };
        forceItem.Click += (_, _) => { _settings.ForceCloseOnLock = forceItem.Checked; _settings.Save(); };

        var titleItem = new WinForms.ToolStripMenuItem(L.T("Fechar também pelo título da janela (menos preciso)"))
            { CheckOnClick = true, Checked = _settings.CloseByWindowTitle };
        titleItem.Click += (_, _) => { _settings.CloseByWindowTitle = titleItem.Checked; _settings.Save(); };

        var languageItem = new WinForms.ToolStripMenuItem(L.T("Idioma"));
        foreach (var (code, name) in L.Languages)
        {
            var item = new WinForms.ToolStripMenuItem(name) { Checked = code == L.Current };
            item.Click += (_, _) => SetLanguage(code);
            languageItem.DropDownItems.Add(item);
        }

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add(L.T("Abrir o PassSecure"), null, (_, _) => _showMainWindow());
        menu.Items.Add(L.T("Trancar todas as pastas agora"), null, (_, _) => LockAllNow());
        menu.Items.Add(forceItem);
        menu.Items.Add(titleItem);
        menu.Items.Add(autoStartItem);
        menu.Items.Add(languageItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(L.T("Sair"), null, async (_, _) => await ExitAsync());
        return menu;
    }

    /// <summary>Troca o idioma do app e guarda a escolha.</summary>
    public void SetLanguage(string code)
    {
        _settings.Language = L.Normalize(code);
        _settings.Save();
        L.Set(_settings.Language);
    }

    private void OnLanguageChanged()
    {
        var old = _icon.ContextMenuStrip;
        _icon.ContextMenuStrip = BuildMenu();
        _icon.Text = L.T("PassSecure - vigiando as pastas protegidas");
        old?.Dispose();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend) _dispatcher.Invoke(() => SealOpenFoldersNow(final: false));
    }

    private void OnSessionEnding(object sender, SessionEndingEventArgs e) =>
        _dispatcher.Invoke(() => SealOpenFoldersNow(final: true));

    /// <summary>Ícone da marca embutido no app (se faltar, usa o escudo do Windows).</summary>
    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/passsecure.ico"));
            if (resource != null)
            {
                using var stream = resource.Stream;
                return new System.Drawing.Icon(stream, WinForms.SystemInformation.SmallIconSize);
            }
        }
        catch (Exception) { }
        return System.Drawing.SystemIcons.Shield;
    }

    public bool IsOpen(string folder) => _open.ContainsKey(FolderRegistry.Normalize(folder));

    /// <summary>A proteção da pasta foi removida de vez: para de vigiar.</summary>
    public void Forget(string folder)
    {
        var key = FolderRegistry.Normalize(folder);
        _open.Remove(key);
        _registry.Remove(key);
    }

    /// <summary>Pede a senha e abre a pasta no Explorador (botão "Abrir pasta").</summary>
    public void OpenFolder(string folder)
    {
        var key = FolderRegistry.Normalize(folder);
        _registry.Add(key);
        if (_open.ContainsKey(key)) { ShowInExplorer(key, null); return; }
        if (!_prompting) PromptUnlock(key, null);
    }

    /// <summary>Tranca uma pasta aberta agora, sem esperar a janela fechar.</summary>
    public void LockNow(string folder)
    {
        var key = FolderRegistry.Normalize(folder);
        if (!_open.Remove(key)) return;
        foreach (var window in ExplorerWindows.Snapshot().Where(x => FolderRegistry.IsSameOrUnder(x.Path, key)))
            LeaveFolder(window.Window, key);
        StateChanged?.Invoke();
        _ = SealAsync(key, TimeSpan.Zero, closing: true, force: true);
    }

    public void LockAllNow()
    {
        foreach (var folder in _open.Keys.ToList()) LockNow(folder);
    }

    public void NotifyHidden()
    {
        if (_hiddenNoticeShown) return;
        _hiddenNoticeShown = true;
        Balloon(L.T("O PassSecure2 continua na bandeja, vigiando as pastas protegidas. Para fechar de vez: botão direito no ícone > Sair."), false);
    }

    // ───────────── Vigia ─────────────

    private void Tick()
    {
        if (_prompting) return;
        _tick++;

        var folders = _registry.All().Where(f => Directory.Exists(f) && _service.IsProtected(f)).ToList();
        foreach (var gone in _open.Keys.Where(k => !folders.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList()) _open.Remove(gone);
        if (folders.Count == 0) return;

        var windows = ExplorerWindows.Snapshot();
        foreach (var folder in folders)
        {
            var inside = windows.Where(w => FolderRegistry.IsSameOrUnder(w.Path, folder)).ToList();

            if (_open.TryGetValue(folder, out var session))
            {
                if (inside.Count > 0) { session.SeenWindow = true; session.Misses = 0; }
                else if (session.SeenWindow || DateTime.UtcNow - session.OpenedAtUtc > OpenGrace)
                {
                    if (++session.Misses >= MissesToClose)
                    {
                        _open.Remove(folder);
                        StateChanged?.Invoke();
                        _ = SealAsync(folder, TimeSpan.Zero, closing: true, force: true);
                    }
                }
            }
            else if (inside.Count > 0)
            {
                if (_snoozeUntilUtc.TryGetValue(folder, out var until) && until > DateTime.UtcNow) continue;
                PromptUnlock(folder, inside[0].Window);
                return; // o estado mudou; o próximo ciclo recomeça do zero
            }
            else if (_tick % SealEveryTicks == 0)
            {
                _ = SealAsync(folder, NewFileAge, closing: false);
            }
        }
    }

    private void PromptUnlock(string folder, object? window)
    {
        _prompting = true;
        try
        {
            if (window != null) LeaveFolder(window, folder);

            var dialog = new UnlockWindow(_service, folder, () => _open[folder] = new Session());
            if (dialog.ShowDialog() == true)
            {
                _warned.Remove(folder);
                ShowInExplorer(folder, window);
                StateChanged?.Invoke();
                if (dialog.Unverified > 0)
                    MessageDialog.Warn(null,
                        L.F("{0} arquivo(s) desta pasta não foram trancados por um aparelho seu. Eles foram separados na subpasta \"{1}\".\n\nSe você não reconhece esses arquivos, não abra: alguém com acesso à pasta pode tê-los colocado ali.", dialog.Unverified, FolderProtectionService.QuarantineFolder),
                        L.T("Arquivos de origem não confirmada"));
            }
            else
            {
                _snoozeUntilUtc[folder] = DateTime.UtcNow.AddSeconds(4);
            }
        }
        catch (Exception ex) { Balloon(ex.Message, true); }
        finally { _prompting = false; }
    }

    /// <summary>Tira a janela do Explorador de dentro da pasta (vai para a pasta de cima).</summary>
    private static void LeaveFolder(object window, string folder)
    {
        var parent = Path.GetDirectoryName(folder);
        if (string.IsNullOrEmpty(parent) || !ExplorerWindows.Navigate(window, parent)) ExplorerWindows.Close(window);
    }

    private static void ShowInExplorer(string folder, object? window)
    {
        if (window != null && ExplorerWindows.Navigate(window, folder)) return;
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true }); }
        catch (Exception) { }
    }

    /// <summary>Tranca a pasta (roda fora da thread da interface). Se sobrar arquivo em uso e
    /// <paramref name="forceGrace"/> vier preenchido, fecha os programas que os seguram e tenta de novo.</summary>
    private (SealResult Result, bool CanSeal, IReadOnlyList<string> Closed) SealCore(string folder, TimeSpan minAge, TimeSpan? forceGrace)
    {
        IReadOnlyList<string> closed = new List<string>();
        if (_service.CountUnprotectedFiles(folder) == 0) return (default, true, closed);
        if (!_service.CanSeal(folder)) return (default, false, closed);

        // Antes de trancar: fecha quem está com arquivos da pasta abertos (mesmo sem travar o arquivo).
        if (forceGrace != null)
            closed = FileLockers.CloseProgramsUsing(folder, _service.UnprotectedFiles(folder), forceGrace.Value, _settings.CloseByWindowTitle);

        var result = _service.Seal(folder, null, default, minAge);
        if (result.Pending > 0 && forceGrace != null)
        {
            // Sobrou arquivo travado por um programa que não fechou a tempo: encerra na hora e tenta de novo.
            var more = FileLockers.CloseProgramsUsing(folder, _service.UnprotectedFiles(folder), TimeSpan.Zero, _settings.CloseByWindowTitle);
            closed = closed.Concat(more).ToList();
            var again = _service.Seal(folder, null, default, minAge);
            result = new SealResult(result.Sealed + again.Sealed, again.Pending);
        }
        return (result, true, closed);
    }

    private async Task SealAsync(string folder, TimeSpan minAge, bool closing, bool force = false)
    {
        if (!await Busy.Gate.WaitAsync(closing ? 60_000 : 0)) return;
        bool changed = closing;
        try
        {
            if (_open.ContainsKey(folder)) return; // foi aberta de novo enquanto esperava

            TimeSpan? forceGrace = force && _settings.ForceCloseOnLock ? ForceGrace : null;
            var result = await Task.Run(() => SealCore(folder, minAge, forceGrace));

            if (!result.CanSeal)
            {
                if (_warned.Add(folder))
                    Balloon(L.F("Há arquivos sem proteção em \"{0}\". Abra a pasta uma vez com a senha para ativar a proteção automática.", Path.GetFileName(folder)), true);
                return;
            }
            changed |= result.Result.Sealed > 0;
            if (result.Result.Sealed > 0)
                Balloon(closing
                    ? L.F("Pasta \"{0}\" trancada: {1} arquivo(s) protegido(s).", Path.GetFileName(folder), result.Result.Sealed)
                    : L.F("{0} arquivo(s) novo(s) protegido(s) em \"{1}\".", result.Result.Sealed, Path.GetFileName(folder)), false);
            if (result.Closed.Count > 0)
                Balloon(L.F("Programa(s) fechado(s) para trancar a pasta: {0}.", string.Join(", ", result.Closed.Distinct())), true);
            if (closing && result.Result.Pending > 0)
                Balloon(L.F("{0} arquivo(s) ainda em uso e não foi possível fechar o programa. Serão protegidos assim que forem liberados.", result.Result.Pending), true);
        }
        catch (Exception ex)
        {
            if (_warned.Add(folder)) Balloon(L.F("Não foi possível trancar \"{0}\": {1}", Path.GetFileName(folder), ex.Message), true);
        }
        finally
        {
            Busy.Gate.Release();
            if (changed) StateChanged?.Invoke();
        }
    }

    // ───────────── Sair / desligar ─────────────

    private async Task ExitAsync()
    {
        _timer.Stop();
        var open = _open.Keys.ToList();
        _open.Clear();
        foreach (var folder in open) await SealAsync(folder, TimeSpan.Zero, closing: true, force: true);
        _exit();
    }

    /// <summary>
    /// O PC está desligando, reiniciando, saindo da conta ou indo dormir: tranca tudo que estiver aberto
    /// AGORA, sem esperar ninguém. Programas usando os arquivos são encerrados na hora.
    /// Roda na thread da interface e só volta quando terminar (é o que segura o desligamento).
    /// </summary>
    public void SealOpenFoldersNow(bool final)
    {
        if (final) _timer.Stop();
        var open = _open.Keys.ToList();
        _open.Clear();
        if (open.Count == 0) return;
        if (!Busy.Gate.Wait(3000)) return; // outra operação no meio: o que sobrar é trancado quando o app voltar
        try
        {
            // Mesmo com pressa, dá um instante para os programas fecharem sozinhos (e salvarem) antes de encerrar.
            TimeSpan? forceGrace = _settings.ForceCloseOnLock ? TimeSpan.FromSeconds(final ? 2 : 1) : null;
            foreach (var folder in open)
            {
                try { SealCore(folder, TimeSpan.Zero, forceGrace); }
                catch (Exception) { /* o que sobrar é trancado na próxima vez que o app iniciar */ }
            }
        }
        finally { Busy.Gate.Release(); }
        if (!final) StateChanged?.Invoke();
    }

    // ───────────── Iniciar com o Windows ─────────────

    public static bool AutoStart
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunValue) != null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(RunValue, $"\"{Environment.ProcessPath}\" --tray");
            else key.DeleteValue(RunValue, throwOnMissingValue: false);
        }
    }

    private void Balloon(string text, bool warning) =>
        _icon.ShowBalloonTip(5000, "PassSecure", text, warning ? WinForms.ToolTipIcon.Warning : WinForms.ToolTipIcon.Info);

    public void Dispose()
    {
        L.Changed -= OnLanguageChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionEnding -= OnSessionEnding;
        _timer.Stop();
        _icon.Visible = false;
        _icon.Dispose();
    }
}
