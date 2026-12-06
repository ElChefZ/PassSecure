using PassSecure2.Core.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using PassSecure2.Core.Protection;

namespace PassSecure2.Linux;

/// <summary>
/// Fica na bandeja do Omarchy e cuida das pastas protegidas:
///  • uma pasta trancada aparece numa janela do Nautilus → pede a senha;
///  • senha certa → abre tudo (o Nautilus atualiza sozinho);
///  • nenhuma janela do Nautilus mostra mais a pasta → tranca tudo de novo, sem senha;
///  • arquivo novo numa pasta trancada → é protegido sozinho;
///  • o PC vai dormir, desligar ou reiniciar → tranca antes.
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

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan OpenGrace = TimeSpan.FromSeconds(20);  // tempo para a janela da pasta aparecer
    private static readonly TimeSpan NewFileAge = TimeSpan.FromSeconds(3);  // espera a cópia terminar
    private static readonly TimeSpan ForceGrace = TimeSpan.FromSeconds(4);  // tempo para o programa fechar sozinho
    private const int SealEveryTicks = 4;
    private const int MissesToClose = 2;

    private readonly FolderProtectionService _service;
    private readonly FolderRegistry _registry;
    private readonly AppSettings _settings;
    private readonly Action _showMainWindow;
    private readonly Func<Task> _exit;
    private readonly TrayIcon _icon;
    private readonly DispatcherTimer _timer;
    private readonly SessionGuard _guard;
    private readonly Dictionary<string, Session> _open = new(StringComparer.Ordinal);
    private readonly HashSet<string> _dismissed = new(StringComparer.Ordinal); // recusou a senha / trancou à mão: espera sair da pasta
    private readonly HashSet<string> _warned = new(StringComparer.Ordinal);
    private bool _prompting, _polling, _unknownWarned;
    private int _tick;

    /// <summary>Uma pasta abriu, trancou ou teve arquivos protegidos (para a tela principal se atualizar).</summary>
    public event Action? StateChanged;

    public TrayController(FolderProtectionService service, FolderRegistry registry, AppSettings settings, Action showMainWindow, Func<Task> exit)
    {
        _service = service;
        _registry = registry;
        _settings = settings;
        _showMainWindow = showMainWindow;
        _exit = exit;

        // Se o PC desligar de repente com uma pasta aberta, ela só é trancada quando o app voltar a rodar:
        // por isso ele passa a iniciar junto com o sistema na primeira vez (dá para desligar no menu).
        if (!_settings.AutoStartInitialized)
        {
            try { AutoStart.Set(true); } catch (Exception) { }
            _settings.AutoStartInitialized = true;
            _settings.Save();
        }

        _icon = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://PassSecure/Assets/passsecure.png"))),
            ToolTipText = L.T("PassSecure - vigiando as pastas protegidas"),
            Menu = BuildMenu(),
            IsVisible = true,
        };
        _icon.Clicked += (_, _) => _showMainWindow();
        L.Changed += OnLanguageChanged;
        if (Application.Current != null) TrayIcon.SetIcons(Application.Current, new TrayIcons { _icon });

        _timer = new DispatcherTimer { Interval = PollInterval };
        _timer.Tick += async (_, _) =>
        {
            TrayStatusFix.Apply(_icon);
            await TickAsync();
        };
        _timer.Start();

        _guard = new SessionGuard(final => Dispatcher.UIThread.Invoke(() => SealOpenFoldersNow(final)));

        // Ao iniciar, nenhuma pasta está aberta: se sobrou arquivo aberto (PC desligou de repente, app encerrado),
        // tranca imediatamente.
        foreach (var folder in _registry.All())
            if (Directory.Exists(folder) && _service.IsProtected(folder))
                _ = SealAsync(folder, TimeSpan.Zero, closing: true);
    }

    public bool IsOpen(string folder) => _open.ContainsKey(FolderRegistry.Normalize(folder));

    /// <summary>A proteção da pasta foi removida de vez: para de vigiar.</summary>
    public void Forget(string folder)
    {
        var key = FolderRegistry.Normalize(folder);
        _open.Remove(key);
        _registry.Remove(key);
    }

    /// <summary>Pede a senha e abre a pasta no Nautilus (botão "Abrir pasta..." ou extensão do Nautilus).</summary>
    public async Task OpenFolderAsync(string folder, Window? owner = null)
    {
        var key = FolderRegistry.Normalize(folder);
        if (!Directory.Exists(key) || !_service.IsProtected(key)) return;
        _registry.Add(key);
        if (_open.ContainsKey(key)) { ShowInFileManager(key); return; }
        if (_prompting) return;
        if (await PromptUnlockAsync(key, owner)) ShowInFileManager(key);
    }

    /// <summary>Tranca uma pasta aberta agora, sem esperar a janela fechar.</summary>
    public void LockNow(string folder)
    {
        var key = FolderRegistry.Normalize(folder);
        if (!_open.Remove(key)) return;
        _dismissed.Add(key); // o Nautilus continua na pasta: não pedir a senha de novo até sair dela
        StateChanged?.Invoke();
        _ = SealAsync(key, TimeSpan.Zero, closing: true, force: true);
    }

    public void LockAllNow()
    {
        foreach (var folder in _open.Keys.ToList()) LockNow(folder);
    }

    // ───────────── Vigia ─────────────

    private async Task TickAsync()
    {
        if (_prompting || _polling) return;
        _polling = true;
        try
        {
            _tick++;
            var folders = _registry.All().Where(f => Directory.Exists(f) && _service.IsProtected(f)).ToList();
            foreach (var gone in _open.Keys.Where(k => !folders.Contains(k, StringComparer.Ordinal)).ToList()) _open.Remove(gone);
            if (folders.Count == 0) return;

            var snapshot = await Task.Run(NautilusWindows.Query);
            if (!snapshot.Known && !_unknownWarned)
            {
                _unknownWarned = true;
                Notifier.Show(L.T("Não consegui ver as janelas do Nautilus. Abra e tranque as pastas pelo ícone do PassSecure na bandeja."), true);
            }

            foreach (var folder in folders)
            {
                bool inside = snapshot.Paths.Any(p => FolderRegistry.IsSameOrUnder(p, folder));

                if (_open.TryGetValue(folder, out var session))
                {
                    if (!snapshot.Known) continue; // sem informação: nunca tranca "por engano" com a pasta em uso
                    if (inside) { session.SeenWindow = true; session.Misses = 0; }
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
                else if (inside)
                {
                    if (_dismissed.Contains(folder))
                    {
                        // Pedido de senha recusado, mas o Nautilus segue na pasta trancada:
                        // o que for colocado nela também é protegido sozinho.
                        if (_tick % SealEveryTicks == 0) _ = SealAsync(folder, NewFileAge, closing: false);
                        continue;
                    }
                    if (_service.CountUnprotectedFiles(folder) > 0 && !_service.CanSeal(folder)) continue;
                    _polling = false;
                    if (!await PromptUnlockAsync(folder, null)) _dismissed.Add(folder);
                    return; // o estado mudou; o próximo ciclo recomeça do zero
                }
                else
                {
                    if (snapshot.Known) _dismissed.Remove(folder);
                    if (_tick % SealEveryTicks == 0) _ = SealAsync(folder, NewFileAge, closing: false);
                }
            }
        }
        catch (Exception) { }
        finally { _polling = false; }
    }

    private async Task<bool> PromptUnlockAsync(string folder, Window? owner)
    {
        _prompting = true;
        try
        {
            var dialog = new UnlockWindow(_service, folder, () => _open[folder] = new Session());
            if (!await Dialogs.ShowAsync(dialog, owner)) return false;
            _warned.Remove(folder);
            _dismissed.Remove(folder);
            StateChanged?.Invoke();
            if (dialog.Unverified > 0)
                await MessageDialog.Warn(owner,
                    L.F("{0} arquivo(s) desta pasta não foram trancados por um aparelho seu. Eles foram separados na subpasta \"{1}\".\n\nSe você não reconhece esses arquivos, não abra: alguém com acesso à pasta pode tê-los colocado ali.", dialog.Unverified, FolderProtectionService.QuarantineFolder),
                    L.T("Arquivos de origem não confirmada"));
            return true;
        }
        catch (Exception ex) { Notifier.Show(ex.Message, true); return false; }
        finally { _prompting = false; }
    }

    private static void ShowInFileManager(string folder)
    {
        // Gerenciador de arquivos padrão (Folio ou Nautilus); o Nautilus fica de reserva.
        if (!SystemTools.Launch("xdg-open", folder)) SystemTools.Launch("nautilus", "--new-window", folder);
    }

    /// <summary>Tranca a pasta (roda fora da thread da interface). Com <paramref name="forceGrace"/>, antes fecha
    /// os programas que estão com arquivos da pasta abertos.</summary>
    private (SealResult Result, bool CanSeal, IReadOnlyList<string> Closed) SealCore(string folder, TimeSpan minAge, TimeSpan? forceGrace)
    {
        IReadOnlyList<string> closed = [];
        if (_service.CountUnprotectedFiles(folder) == 0) return (default, true, closed);
        if (!_service.CanSeal(folder)) return (default, false, closed);

        if (forceGrace != null)
            closed = FileLockers.CloseProgramsUsing(folder, _service.UnprotectedFiles(folder), forceGrace.Value, _settings.CloseByWindowTitle);

        var result = _service.Seal(folder, null, default, minAge);
        if (result.Pending > 0 && forceGrace != null)
        {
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
            var name = Path.GetFileName(folder);

            if (!result.CanSeal)
            {
                if (_warned.Add(folder))
                    Notifier.Show(L.F("Há arquivos sem proteção em \"{0}\". Abra a pasta uma vez com a senha para ativar a proteção automática.", name), true);
                return;
            }
            changed |= result.Result.Sealed > 0;
            if (result.Result.Sealed > 0)
                Notifier.Show(closing
                    ? L.F("Pasta \"{0}\" trancada: {1} arquivo(s) protegido(s).", name, result.Result.Sealed)
                    : L.F("{0} arquivo(s) novo(s) protegido(s) em \"{1}\".", result.Result.Sealed, name));
            if (result.Closed.Count > 0)
                Notifier.Show(L.F("Programa(s) fechado(s) para trancar a pasta: {0}.", string.Join(", ", result.Closed.Distinct())), true);
            if (closing && result.Result.Pending > 0)
                Notifier.Show(L.F("{0} arquivo(s) ainda em uso. Serão protegidos assim que forem liberados.", result.Result.Pending), true);
        }
        catch (Exception ex)
        {
            if (_warned.Add(folder)) Notifier.Show(L.F("Não foi possível trancar \"{0}\": {1}", Path.GetFileName(folder), ex.Message), true);
        }
        finally
        {
            Busy.Gate.Release();
            if (changed) StateChanged?.Invoke();
        }
    }

    // ───────────── Sair / dormir / desligar ─────────────

    private async Task ExitAsync()
    {
        _timer.Stop();
        var open = _open.Keys.ToList();
        _open.Clear();
        foreach (var folder in open) await SealAsync(folder, TimeSpan.Zero, closing: true, force: true);
        await _exit();
    }

    /// <summary>
    /// O PC vai dormir, desligar, reiniciar ou o app está sendo encerrado: tranca tudo que estiver aberto AGORA.
    /// Roda na thread da interface e só volta quando terminar (é o que segura o sistema).
    /// </summary>
    public void SealOpenFoldersNow(bool final)
    {
        if (final) _timer.Stop();
        var open = _open.Keys.ToList();
        _open.Clear();
        foreach (var f in open) _dismissed.Add(f);
        if (open.Count == 0) return;
        if (!Busy.Gate.Wait(3000)) return; // outra operação no meio: o que sobrar é trancado quando o app voltar
        try
        {
            // Mesmo com pressa, dá um instante para os programas fecharem sozinhos (e salvarem) antes de encerrar.
            TimeSpan? forceGrace = _settings.ForceCloseOnLock ? TimeSpan.FromSeconds(1) : null;
            foreach (var folder in open)
            {
                try { SealCore(folder, TimeSpan.Zero, forceGrace); }
                catch (Exception) { /* o que sobrar é trancado na próxima vez que o app iniciar */ }
            }
        }
        finally { Busy.Gate.Release(); }
        if (!final) StateChanged?.Invoke();
    }

    /// <summary>Menu da bandeja no idioma atual (refeito quando o idioma muda).</summary>
    private NativeMenu BuildMenu()
    {
        var autoStartItem = new NativeMenuItem(L.T("Iniciar com o sistema"))
        {
            ToggleType = NativeMenuItemToggleType.CheckBox,
            IsChecked = AutoStart.IsEnabled,
        };
        autoStartItem.Click += (_, _) =>
        {
            try { AutoStart.Set(!AutoStart.IsEnabled); }
            catch (Exception ex) { Notifier.Show(L.T("Não foi possível alterar: ") + ex.Message, true); }
            autoStartItem.IsChecked = AutoStart.IsEnabled;
        };

        var forceItem = new NativeMenuItem(L.T("Ao trancar, fechar programas que usam os arquivos"))
        {
            ToggleType = NativeMenuItemToggleType.CheckBox,
            IsChecked = _settings.ForceCloseOnLock,
        };
        forceItem.Click += (_, _) =>
        {
            _settings.ForceCloseOnLock = !_settings.ForceCloseOnLock;
            forceItem.IsChecked = _settings.ForceCloseOnLock;
            _settings.Save();
        };
        var titleItem = new NativeMenuItem(L.T("Fechar também pelo título da janela (menos preciso)"))
        {
            ToggleType = NativeMenuItemToggleType.CheckBox,
            IsChecked = _settings.CloseByWindowTitle,
        };
        titleItem.Click += (_, _) =>
        {
            _settings.CloseByWindowTitle = !_settings.CloseByWindowTitle;
            titleItem.IsChecked = _settings.CloseByWindowTitle;
            _settings.Save();
        };

        var languageMenu = new NativeMenu();
        foreach (var (code, name) in L.Languages)
        {
            var item = new NativeMenuItem(name) { ToggleType = NativeMenuItemToggleType.Radio, IsChecked = code == L.Current };
            item.Click += (_, _) => SetLanguage(code);
            languageMenu.Items.Add(item);
        }
        var languageItem = new NativeMenuItem(L.T("Idioma")) { Menu = languageMenu };

        var openItem = new NativeMenuItem(L.T("Abrir o PassSecure"));
        openItem.Click += (_, _) => _showMainWindow();
        var lockItem = new NativeMenuItem(L.T("Trancar todas as pastas agora"));
        lockItem.Click += (_, _) => LockAllNow();
        var exitItem = new NativeMenuItem(L.T("Sair"));
        exitItem.Click += async (_, _) => await ExitAsync();

        var menu = new NativeMenu();
        menu.Items.Add(openItem);
        menu.Items.Add(lockItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(forceItem);
        menu.Items.Add(titleItem);
        menu.Items.Add(autoStartItem);
        menu.Items.Add(languageItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(exitItem);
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
        _icon.Menu = BuildMenu();
        _icon.ToolTipText = L.T("PassSecure - vigiando as pastas protegidas");
    }

    public void Dispose()
    {
        L.Changed -= OnLanguageChanged;
        _timer.Stop();
        _guard.Dispose();
        _icon.IsVisible = false;
        _icon.Dispose();
    }
}
