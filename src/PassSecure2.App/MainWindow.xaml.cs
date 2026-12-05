using PassSecure2.Core.Localization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using PassSecure2.Core.Audit;
using PassSecure2.Core.Protection;
using PassSecure2.Core.Security;

namespace PassSecure2.App;

public partial class MainWindow : Window
{
    private readonly FolderProtectionService _service;
    private readonly AuditLog _audit;
    private readonly FolderRegistry _registry;
    private TrayController? _tray;

    public MainWindow(FolderProtectionService service, AuditLog audit, FolderRegistry registry)
    {
        _service = service;
        _audit = audit;
        _registry = registry;
        InitializeComponent();
        FillLanguages();
        Meter.Attach(PasswordBox);
        IdentityText.Text = L.F("Este aparelho: {0}", L.DeviceName(_service.Identity.Name));
        RefreshState();
    }

    /// <summary>Vigia da bandeja: pede a senha ao abrir a pasta e tranca ao fechar.</summary>
    public TrayController? Tray
    {
        get => _tray;
        set
        {
            _tray = value;
            if (_tray != null) _tray.StateChanged += RefreshFromOutside;
        }
    }

    /// <summary>Algo mudou fora desta tela (pasta abriu, trancou, arquivos protegidos).</summary>
    public void RefreshFromOutside()
    {
        if (IsEnabled && IsVisible) RefreshState();
    }

    private string Folder => FolderBox.Text;

    /// <summary>Pasta mostrada na tela (usada para reabrir a janela no novo idioma sem perder a escolha).</summary>
    public string SelectedFolder
    {
        get => FolderBox.Text;
        set { FolderBox.Text = value; RefreshState(); }
    }

    /// <summary>Para de ouvir a bandeja (a janela vai ser trocada por outra no novo idioma).</summary>
    public void Detach()
    {
        if (_tray != null) _tray.StateChanged -= RefreshFromOutside;
    }

    private bool _languageReady;

    private void FillLanguages()
    {
        foreach (var (_, name) in Core.Localization.L.Languages) LanguageBox.Items.Add(name);
        LanguageBox.SelectedIndex = Math.Max(0, Core.Localization.L.Languages.ToList().FindIndex(l => l.Code == Core.Localization.L.Current));
        _languageReady = true;
    }

    private void Language_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_languageReady || LanguageBox.SelectedIndex < 0) return;
        _tray?.SetLanguage(Core.Localization.L.Languages[LanguageBox.SelectedIndex].Code);
    }

    // ───────────── Estado da tela ─────────────

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = L.T("Escolha a pasta") };
        if (dialog.ShowDialog(this) == true)
        {
            FolderBox.Text = dialog.FolderName;
            if (_service.IsProtected(dialog.FolderName)) _registry.Add(dialog.FolderName); // passa a ser vigiada
            RefreshState();
        }
    }

    private void Method_Changed(object sender, RoutedEventArgs e)
    {
        if (PasswordPanel == null || PhrasePanel == null) return; // durante InitializeComponent
        bool protectedView = MethodPanel.Visibility == Visibility.Visible;
        bool phrase = protectedView && UsePhrase.IsChecked == true;
        bool identity = protectedView && UseIdentity.IsChecked == true;
        PasswordPanel.Visibility = phrase || identity ? Visibility.Collapsed : Visibility.Visible;
        PhrasePanel.Visibility = phrase ? Visibility.Visible : Visibility.Collapsed;
        // Gerenciar (trocar senha/chave) é só para o dono.
        ChangePasswordButton.IsEnabled = RotateButton.IsEnabled = !identity;
    }

    private void RefreshState()
    {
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
                    detail = L.T("Os arquivos estão liberados para uso. Ao fechar a janela da pasta, tudo é trancado de novo sozinho.");
                }
                else
                {
                    kind = "Locked";
                    title = L.T("Pasta trancada");
                    var lines = new List<string> { L.T("Os arquivos estão criptografados. Abrir a pasta pede a senha.") };
                    if (!info.SignedByThisDevice)
                        lines.Add(L.F("Os dados de controle foram gravados por outro aparelho ({0}). Se a pasta não veio de outro PC seu, alguém pode ter mexido nela.", info.SignerName ?? L.T("desconhecido")));
                    if (info.Recipients.Count > 0) lines.Add(L.F("Compartilhada com {0} pessoa(s).", info.Recipients.Count));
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

        AddNewButton.Visibility = info != null && !isOpen && newFiles > 0 ? Visibility.Visible : Visibility.Collapsed;
        OpenButton.Visibility = info != null && !isOpen ? Visibility.Visible : Visibility.Collapsed;
        LockButton.Visibility = info != null && isOpen ? Visibility.Visible : Visibility.Collapsed;

        ProtectButton.Visibility = isProtected ? Visibility.Collapsed : Visibility.Visible;
        ProtectButton.IsEnabled = exists && !isProtected;
        UnprotectButton.IsEnabled = info != null;
        MethodPanel.Visibility = ManagePanel.Visibility = info != null ? Visibility.Visible : Visibility.Collapsed;
        ConfirmPanel.Visibility = isProtected ? Visibility.Collapsed : Visibility.Visible;
        Meter.Visibility = isProtected ? Visibility.Collapsed : Visibility.Visible; // medidor só ao criar a senha
        UseIdentity.Visibility = info?.CanOpenWithIdentity == true ? Visibility.Visible : Visibility.Collapsed;

        if (info?.CanOpenWithIdentity == true) UseIdentity.IsChecked = true;   // abre sem senha, sem perguntar
        else if (UseIdentity.IsChecked == true || info == null) UsePassword.IsChecked = true;
        Method_Changed(this, new RoutedEventArgs());
    }

    /// <summary>Cartão de estado: ícone, cor e texto conforme a situação da pasta.</summary>
    private void ApplyStatus(string kind, string title, string detail)
    {
        var (icon, color, soft) = kind switch
        {
            "Locked" => ("IconLock", "AccentBrush", "AccentSoftBrush"),
            "Open" => ("IconLockOpen", "SuccessBrush", "SuccessSoftBrush"),
            "Unprotected" => ("IconShieldSlash", "WarningBrush", "WarningSoftBrush"),
            "Warning" => ("IconWarning", "WarningBrush", "WarningSoftBrush"),
            "Error" => ("IconWarning", "DangerBrush", "DangerSoftBrush"),
            _ => ("IconFolder", "TextSecondaryBrush", "NeutralSoftBrush"),
        };
        StatusIcon.Data = (Geometry)FindResource(icon);
        StatusIcon.Fill = (Brush)FindResource(color);
        StatusBadge.Background = (Brush)FindResource(soft);
        StatusTitle.Text = title;
        StatusText.Text = detail;
    }

    private UnlockRequest? CurrentUnlock()
    {
        if (UseIdentity.IsChecked == true && UseIdentity.Visibility == Visibility.Visible) return UnlockRequest.WithIdentity();
        if (UsePhrase.IsChecked == true)
        {
            if (!PhraseBox.IsComplete) { ShowError(L.T("Preencha as 12 palavras de recuperação, na ordem (pastas antigas: as 7 primeiras).")); return null; }
            return UnlockRequest.WithPhrase(PhraseBox.Text);
        }
        if (string.IsNullOrEmpty(PasswordBox.Password)) { ShowError(L.T("Digite a senha.")); return null; }
        return UnlockRequest.WithPassword(PasswordBox.Password);
    }

    // ───────────── Proteger / desproteger ─────────────

    private async void Protect_Click(object sender, RoutedEventArgs e)
    {
        var error = PasswordPolicy.Validate(PasswordBox.Password, ConfirmBox.Password);
        if (error != null) { ShowError(error); return; }
        if (!StrengthMeter.ConfirmIfPredictable(this, PasswordBox.Password)) return;

        if (!Confirm(L.T("Proteger esta pasta?"),
                     L.T("Todos os arquivos serão criptografados e os nomes ficarão escondidos (cada arquivo vira um nome aleatório; nomes e subpastas voltam ao abrir).\n\nDepois disso a pasta pede a senha ao ser aberta, tranca sozinha ao fechar e protege o que for colocado nela, enquanto o PassSecure estiver rodando na bandeja.\n\nEm seguida você verá 12 palavras de recuperação. Sem a senha e sem as palavras, NÃO há como recuperar os arquivos."),
                     L.T("Proteger")))
            return;

        var folder = Folder;
        var password = PasswordBox.Password;
        var words = await RunAsync(p => _service.Protect(folder, password, p));
        bool done = words != null;
        ShowWords(words);
        if (done) _registry.Add(folder); // passa a ser vigiada: pede senha ao abrir, protege o que entrar
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (_tray == null || !Directory.Exists(Folder)) return;
        _tray.OpenFolder(Folder);
        RefreshState();
    }

    private void Lock_Click(object sender, RoutedEventArgs e)
    {
        _tray?.LockNow(Folder);
        RefreshState();
    }

    private async void Unprotect_Click(object sender, RoutedEventArgs e)
    {
        var unlock = CurrentUnlock();
        if (unlock == null) return;
        if (!Confirm(L.T("Remover a proteção de vez?"),
                     L.T("Todos os arquivos voltam ao normal e a pasta deixa de pedir senha.\n\nPara só usar os arquivos, prefira \"Abrir pasta...\"."),
                     L.T("Remover proteção"), danger: true))
            return;
        var folder = Folder;
        if (await RunAsync(p => { _service.Unprotect(folder, unlock, p); return true; }))
        {
            if (_tray != null) _tray.Forget(folder); else _registry.Remove(folder);
            RefreshState();
            Info(L.T("Proteção removida. A pasta voltou ao normal."));
        }
    }

    private async void AddNew_Click(object sender, RoutedEventArgs e)
    {
        var folder = Folder;
        int? count;
        if (_service.CanSeal(folder))
        {
            // Trancar não precisa de senha: usa a chave pública da pasta.
            count = await RunAsync<int?>(p => _service.Seal(folder, p).Sealed);
        }
        else
        {
            var unlock = CurrentUnlock();
            if (unlock == null) return;
            count = await RunAsync<int?>(p => _service.ProtectNewFiles(folder, unlock, p));
        }
        if (count != null) Info(L.F("{0} arquivo(s) novo(s) protegido(s). A senha e as palavras continuam as mesmas.", count));
    }

    // ───────────── Gestão de chaves ─────────────
    // (O compartilhamento já existe no núcleo — FolderProtectionService.Share/Revoke — mas fica fora da tela por enquanto.)

    private async void ChangePassword_Click(object sender, RoutedEventArgs e)
    {
        var unlock = CurrentUnlock();
        if (unlock == null) return;
        var prompt = new NewPasswordWindow(L.T("Nova senha da pasta:")) { Owner = this };
        if (prompt.ShowDialog() != true) return;

        var folder = Folder;
        var newPassword = prompt.Password;
        var words = await RunAsync(_ => _service.ChangePassword(folder, unlock, newPassword));
        if (words != null)
        {
            Info(L.T("Senha trocada. Você vai ver as novas palavras de recuperação; as antigas não funcionam mais."));
            ShowWords(words);
        }
    }

    private async void Rotate_Click(object sender, RoutedEventArgs e)
    {
        var unlock = CurrentUnlock();
        if (unlock == null) return;
        if (!Confirm(L.T("Trocar a chave da pasta?"),
                     L.T("Uma chave nova é gerada e todos os arquivos são criptografados de novo.\n\nUse se você acha que alguém pode ter visto a chave. A senha continua a mesma, mas as palavras de recuperação mudam."),
                     L.T("Trocar chave")))
            return;

        string? password = null;
        if (unlock.Method != UnlockMethod.Password)
        {
            var prompt = new NewPasswordWindow(L.T("Defina a senha da pasta:")) { Owner = this };
            if (prompt.ShowDialog() != true) return;
            password = prompt.Password;
        }

        var folder = Folder;
        var words = await RunAsync(p => _service.RotateKey(folder, unlock, password, p));
        if (words != null)
        {
            Info(L.T("Chave da pasta trocada. Você vai ver as novas palavras de recuperação; as antigas não funcionam mais."));
            ShowWords(words);
        }
    }

    // ───────────── Auditoria ─────────────

    private void Audit_Click(object sender, RoutedEventArgs e) =>
        new AuditWindow(_audit.Verify()) { Owner = this }.ShowDialog();

    // ───────────── Auxiliares ─────────────

    private async Task<T?> RunAsync<T>(Func<IProgress<ProtectionProgress>, T> work)
    {
        SetBusy(true);
        ProgressText.Text = L.T("Gerando chaves...");
        var progress = new Progress<ProtectionProgress>(p =>
        {
            ProgressBarCtrl.Maximum = Math.Max(1, p.Total);
            ProgressBarCtrl.Value = p.Done;
            ProgressText.Text = p.Total == 0 ? "" : $"{p.Done}/{p.Total}  {Path.GetFileName(p.CurrentFile)}";
        });
        await Busy.Gate.WaitAsync();
        try
        {
            return await Task.Run(() => work(progress));
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            return default;
        }
        finally
        {
            Busy.Gate.Release();
            PasswordBox.Clear();
            ConfirmBox.Clear();
            PhraseBox.Clear();
            ProgressText.Text = "";
            ProgressBarCtrl.Value = 0;
            SetBusy(false);
            RefreshState();
        }
    }

    private void ShowWords(string[]? words)
    {
        if (words == null) return;
        new RecoveryWordsWindow(words) { Owner = this }.ShowDialog();
        Array.Clear(words);
    }

    private void SetBusy(bool busy)
    {
        IsEnabled = !busy;
        Cursor = busy ? System.Windows.Input.Cursors.Wait : null;
    }

    private bool Confirm(string title, string message, string? confirmText = null, bool danger = false) =>
        MessageDialog.Confirm(this, title, message, confirmText, danger);

    private void Info(string message) => MessageDialog.Info(this, message);

    private void ShowError(string message) => MessageDialog.Error(this, message);

    private void Support_Click(object sender, RoutedEventArgs e) => new SupportWindow { Owner = this }.ShowDialog();

}
