using PassSecure2.Core.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PassSecure2.Core.Audit;
using PassSecure2.Core.Protection;
using PassSecure2.Core.Security;

namespace PassSecure2.Linux;

public partial class MainWindow : Window
{
    private readonly FolderProtectionService? _service;
    private readonly AuditLog? _audit;
    private readonly FolderRegistry? _registry;
    private TrayController? _tray;
    private bool _busy;

    public MainWindow() { InitializeComponent(); }

    public MainWindow(FolderProtectionService service, AuditLog audit, FolderRegistry registry)
    {
        _service = service;
        _audit = audit;
        _registry = registry;
        InitializeComponent();
        FillLanguages();
        IdentityText.Text = L.F("Este aparelho: {0}", L.DeviceName(service.Identity.Name));
        UsePhrase.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty) MethodChanged(); };
        Meter.Attach(PasswordBox);
        RefreshState();
    }

    /// <summary>Vigia da bandeja: pede a senha ao abrir a pasta no Nautilus e tranca ao fechar.</summary>
    public TrayController? Tray
    {
        get => _tray;
        set
        {
            _tray = value;
            if (_tray != null) _tray.StateChanged += RefreshFromOutside;
        }
    }

    public void RefreshFromOutside()
    {
        if (!_busy && IsVisible) RefreshState();
    }

    /// <summary>Mostra uma pasta já escolhida (pedido vindo do Nautilus ou da bandeja).</summary>
    public void SelectFolder(string folder)
    {
        FolderBox.Text = folder;
        RefreshState();
    }

    private string Folder => FolderBox.Text ?? "";

    /// <summary>Pasta mostrada (para reabrir a janela no novo idioma sem perder a escolha).</summary>
    public string SelectedFolder => Folder;

    /// <summary>Para de ouvir a bandeja (a janela vai ser trocada por outra no novo idioma).</summary>
    public void Detach()
    {
        if (_tray != null) _tray.StateChanged -= RefreshFromOutside;
    }

    private bool _languageReady;

    private void FillLanguages()
    {
        LanguageBox.ItemsSource = L.Languages.Select(l => l.Name).ToList();
        LanguageBox.SelectedIndex = Math.Max(0, L.Languages.ToList().FindIndex(l => l.Code == L.Current));
        _languageReady = true;
    }

    private void Language_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (!_languageReady || LanguageBox.SelectedIndex < 0) return;
        _tray?.SetLanguage(L.Languages[LanguageBox.SelectedIndex].Code);
    }

    // ───────────── Estado da tela ─────────────

    private async void Browse_Click(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = L.T("Escolha a pasta"), AllowMultiple = false });
        var path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        if (string.IsNullOrEmpty(path)) return;
        FolderBox.Text = path;
        if (_service!.IsProtected(path)) _registry!.Add(path); // passa a ser vigiada
        RefreshState();
    }

    private void MethodChanged()
    {
        bool protectedView = MethodPanel.IsVisible;
        bool phrase = protectedView && UsePhrase.IsChecked == true;
        PasswordPanel.IsVisible = !phrase;
        PhrasePanel.IsVisible = phrase;
    }

    private void RefreshState()
    {
        if (_service == null) return;
        bool exists = Directory.Exists(Folder);
        bool isProtected = exists && _service.IsProtected(Folder);
        FolderInfo? info = null;
        int newFiles = 0;
        bool isOpen = isProtected && _tray?.IsOpen(Folder) == true;

        string kind = exists ? "Unprotected" : "None";
        string title = exists ? L.T("Pasta sem proteção") : L.T("Escolha uma pasta");
        string detail = exists
            ? L.T("Crie uma senha abaixo e clique em Proteger pasta.")
            : L.T("Selecione a pasta que você quer proteger com senha.");

        if (isProtected)
        {
            try
            {
                info = _service.GetInfo(Folder);
                if (isOpen)
                {
                    kind = "Open";
                    title = L.T("Pasta aberta");
                    detail = L.T("Os arquivos estão liberados para uso. Ao fechar a janela da pasta no Nautilus, tudo é trancado de novo sozinho.");
                }
                else
                {
                    kind = "Locked";
                    title = L.T("Pasta trancada");
                    var lines = new List<string> { L.T("Os arquivos estão criptografados. Abrir a pasta pede a senha.") };
                    if (!info.SignedByThisDevice)
                        lines.Add(L.F("Os dados de controle foram gravados por outro aparelho ({0}). Se a pasta não veio de outro PC seu, alguém pode ter mexido nela.", info.SignerName ?? L.T("desconhecido")));
                    if (info.RotationPending) lines.Add(L.T("Troca de chave incompleta: clique em Trocar chave de novo."));
                    if (!info.NamesHidden) lines.Add(L.T("Formato antigo, com os nomes dos arquivos visíveis. Para esconder, remova a proteção e proteja de novo."));
                    if (!info.CanAutoProtect) lines.Add(L.T("Proteção automática desligada: abra a pasta uma vez com a senha para ativar."));

                    newFiles = _service.CountUnprotectedFiles(Folder);
                    if (newFiles > 0)
                    {
                        if (info.CanAutoProtect) lines.Add(L.F("{0} arquivo(s) novo(s) serão protegidos em alguns segundos.", newFiles));
                        else
                        {
                            kind = "Warning";
                            lines.Add(L.F("{0} arquivo(s) novo(s) SEM proteção. Clique em Proteger arquivos novos.", newFiles));
                        }
                    }
                    detail = string.Join("\n", lines);
                }
            }
            catch (Exception ex)
            {
                kind = "Error";
                title = L.T("Atenção");
                detail = ex.Message;
            }
        }
        ApplyStatus(kind, title, detail);

        AddNewButton.IsVisible = info != null && !isOpen && newFiles > 0;
        OpenButton.IsVisible = info != null && !isOpen;
        LockButton.IsVisible = info != null && isOpen;
        ProtectButton.IsVisible = !isProtected;
        ProtectButton.IsEnabled = exists && !isProtected;
        UnprotectButton.IsEnabled = info != null;
        MethodPanel.IsVisible = ManagePanel.IsVisible = info != null;
        ConfirmPanel.IsVisible = !isProtected;
        Meter.IsVisible = !isProtected; // medidor só ao criar a senha, não ao digitar a senha para abrir
        if (info == null) UsePassword.IsChecked = true;
        MethodChanged();
    }

    private void ApplyStatus(string kind, string title, string detail)
    {
        var (icon, color, soft) = kind switch
        {
            "Locked" => ("IconLock", "PsAccentBrush", "PsAccentSoftBrush"),
            "Open" => ("IconLockOpen", "PsSuccessBrush", "PsSuccessSoftBrush"),
            "Unprotected" => ("IconShieldSlash", "PsWarningBrush", "PsWarningSoftBrush"),
            "Warning" => ("IconWarning", "PsWarningBrush", "PsWarningSoftBrush"),
            "Error" => ("IconWarning", "PsDangerBrush", "PsDangerSoftBrush"),
            _ => ("IconFolder", "PsTextSecondaryBrush", "PsNeutralSoftBrush"),
        };
        if (this.TryFindResource(icon, out var g) && g is Geometry geometry) StatusIcon.Data = geometry;
        if (this.TryFindResource(color, out var f) && f is IBrush fg) StatusIcon.Foreground = fg;
        if (this.TryFindResource(soft, out var b) && b is IBrush bg) StatusBadge.Background = bg;
        StatusTitle.Text = title;
        StatusText.Text = detail;
    }

    private async Task<UnlockRequest?> CurrentUnlock()
    {
        if (UsePhrase.IsChecked == true)
        {
            if (!PhraseBox.IsComplete)
            {
                await ShowError(L.T("Preencha as 12 palavras de recuperação, na ordem (pastas antigas: as 7 primeiras)."));
                return null;
            }
            return UnlockRequest.WithPhrase(PhraseBox.Text);
        }
        if (string.IsNullOrEmpty(PasswordBox.Text)) { await ShowError(L.T("Digite a senha.")); return null; }
        return UnlockRequest.WithPassword(PasswordBox.Text);
    }

    // ───────────── Proteger / abrir / trancar ─────────────

    private async void Protect_Click(object? sender, RoutedEventArgs e)
    {
        var password = PasswordBox.Text ?? "";
        var error = PasswordPolicy.Validate(password, ConfirmBox.Text ?? "");
        if (error != null) { await ShowError(error); return; }
        if (!await StrengthMeter.ConfirmIfPredictable(this, password)) return;

        if (!await Confirm(L.T("Proteger esta pasta?"),
                L.T("Todos os arquivos serão criptografados e os nomes ficarão escondidos (cada arquivo vira um nome aleatório; nomes e subpastas voltam ao abrir).\n\nDepois disso a pasta pede a senha ao ser aberta no Nautilus, tranca sozinha ao fechar e protege o que for colocado nela, enquanto o PassSecure estiver rodando na bandeja.\n\nEm seguida você verá 12 palavras de recuperação. Sem a senha e sem as palavras, NÃO há como recuperar os arquivos."),
                L.T("Proteger")))
            return;

        var folder = Folder;
        var words = await RunAsync(p => _service!.Protect(folder, password, p));
        if (words == null) return;
        await new RecoveryWordsWindow(words).ShowDialog(this);
        Array.Clear(words);
        _registry!.Add(folder); // passa a ser vigiada
        RefreshState();
    }

    private void Open_Click(object? sender, RoutedEventArgs e)
    {
        if (_tray == null || !Directory.Exists(Folder)) return;
        _ = _tray.OpenFolderAsync(Folder, this);
    }

    private void Lock_Click(object? sender, RoutedEventArgs e)
    {
        _tray?.LockNow(Folder);
        RefreshState();
    }

    private async void Unprotect_Click(object? sender, RoutedEventArgs e)
    {
        var unlock = await CurrentUnlock();
        if (unlock == null) return;
        if (!await Confirm(L.T("Remover a proteção de vez?"),
                L.T("Todos os arquivos voltam ao normal e a pasta deixa de pedir senha.\n\nPara só usar os arquivos, prefira \"Abrir pasta...\"."),
                L.T("Remover proteção"), danger: true))
            return;
        var folder = Folder;
        if (await RunAsync<bool?>(p => { _service!.Unprotect(folder, unlock, p); return true; }) == true)
        {
            if (_tray != null) _tray.Forget(folder); else _registry!.Remove(folder);
            RefreshState();
            await Info(L.T("Proteção removida. A pasta voltou ao normal."));
        }
    }

    private async void AddNew_Click(object? sender, RoutedEventArgs e)
    {
        var folder = Folder;
        int? count;
        if (_service!.CanSeal(folder))
        {
            count = await RunAsync<int?>(p => _service.Seal(folder, p).Sealed); // trancar não precisa de senha
        }
        else
        {
            var unlock = await CurrentUnlock();
            if (unlock == null) return;
            count = await RunAsync<int?>(p => _service.ProtectNewFiles(folder, unlock, p));
        }
        if (count != null) await Info(L.F("{0} arquivo(s) novo(s) protegido(s). A senha e as palavras continuam as mesmas.", count));
    }

    // ───────────── Gestão de chaves ─────────────

    private async void ChangePassword_Click(object? sender, RoutedEventArgs e)
    {
        var unlock = await CurrentUnlock();
        if (unlock == null) return;
        var prompt = new NewPasswordWindow(L.T("Nova senha da pasta:"));
        if (!await Dialogs.ShowAsync(prompt, this)) return;
        var folder = Folder;
        var newPassword = prompt.Password;
        var words = await RunAsync(_ => _service!.ChangePassword(folder, unlock, newPassword));
        if (words == null) return;
        await Info(L.T("Senha trocada. Você vai ver as novas palavras de recuperação; as antigas não funcionam mais."));
        await new RecoveryWordsWindow(words).ShowDialog(this);
        Array.Clear(words);
    }

    private async void Rotate_Click(object? sender, RoutedEventArgs e)
    {
        var unlock = await CurrentUnlock();
        if (unlock == null) return;
        if (!await Confirm(L.T("Trocar a chave da pasta?"),
                L.T("Uma chave nova é gerada e todos os arquivos são criptografados de novo.\n\nUse se você acha que alguém pode ter visto a chave. A senha continua a mesma, mas as palavras de recuperação mudam."),
                L.T("Trocar chave")))
            return;

        string? password = null;
        if (unlock.Method != UnlockMethod.Password)
        {
            var prompt = new NewPasswordWindow(L.T("Defina a senha da pasta:"));
            if (!await Dialogs.ShowAsync(prompt, this)) return;
            password = prompt.Password;
        }
        var folder = Folder;
        var words = await RunAsync(p => _service!.RotateKey(folder, unlock, password, p));
        if (words == null) return;
        await Info(L.T("Chave da pasta trocada. Você vai ver as novas palavras de recuperação; as antigas não funcionam mais."));
        await new RecoveryWordsWindow(words).ShowDialog(this);
        Array.Clear(words);
    }

    private async void Support_Click(object? sender, RoutedEventArgs e) => await new SupportWindow().ShowDialog(this);

    private async void Audit_Click(object? sender, RoutedEventArgs e)
    {
        if (_audit != null) await new AuditWindow(_audit.Verify()).ShowDialog(this);
    }

    // ───────────── Auxiliares ─────────────

    private async Task<T?> RunAsync<T>(Func<IProgress<ProtectionProgress>, T> work)
    {
        SetBusy(true);
        ProgressText.Text = L.T("Gerando chaves (pode levar alguns segundos)...");
        var progress = new Progress<ProtectionProgress>(p =>
        {
            ProgressBarCtrl.Maximum = Math.Max(1, p.Total);
            ProgressBarCtrl.Value = p.Done;
            ProgressText.Text = p.Total == 0 ? "" : $"{p.Done}/{p.Total}  {Path.GetFileName(p.CurrentFile)}";
        });
        string? error = null;
        T? result = default;
        await Busy.Gate.WaitAsync();
        try { result = await Task.Run(() => work(progress)); }
        catch (Exception ex) { error = ex.Message; }
        finally
        {
            Busy.Gate.Release();
            PasswordBox.Text = "";
            ConfirmBox.Text = "";
            PhraseBox.Clear();
            ProgressText.Text = "";
            ProgressBarCtrl.Value = 0;
            SetBusy(false);
            RefreshState();
        }
        if (error != null) await ShowError(error);
        return result;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        IsEnabled = !busy;
        Cursor = busy ? new Cursor(StandardCursorType.Wait) : Cursor.Default;
    }

    private Task<bool> Confirm(string title, string message, string? confirmText = null, bool danger = false) =>
        MessageDialog.Confirm(this, title, message, confirmText, danger);

    private Task Info(string message) => MessageDialog.Info(this, message);

    private Task ShowError(string message) => MessageDialog.Error(this, message);
}
