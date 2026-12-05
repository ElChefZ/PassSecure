using PassSecure2.Core.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using PassSecure2.Core.Protection;

namespace PassSecure2.Linux;

/// <summary>Pede a senha (ou as palavras) e abre a pasta: descriptografa tudo para uso.</summary>
public partial class UnlockWindow : Window, IDialogResult
{
    private readonly FolderProtectionService? _service;
    private readonly string _folder = "";
    private readonly Action? _onUnlocked;
    private bool _busy;

    public bool Result { get; private set; }

    /// <summary>Depois de abrir: quantos arquivos eram de origem não confirmada (foram para a quarentena).</summary>
    public int Unverified { get; private set; }

    public UnlockWindow() { InitializeComponent(); }

    public UnlockWindow(FolderProtectionService service, string folder, Action? onUnlocked = null)
    {
        _service = service;
        _folder = folder;
        _onUnlocked = onUnlocked;
        InitializeComponent();
        FolderText.Text = folder;
        UsePhrase.PropertyChanged += Method_Changed;
        Opened += (_, _) => { Activate(); PasswordBox.Focus(); };
        Closing += (_, e) => { if (_busy) e.Cancel = true; }; // não fecha no meio da abertura
    }

    private void Method_Changed(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != ToggleButton.IsCheckedProperty) return;
        bool phrase = UsePhrase.IsChecked == true;
        PasswordBox.IsVisible = !phrase;
        PhraseBox.IsVisible = phrase;
        if (phrase) PhraseBox.FocusFirst(); else PasswordBox.Focus();
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        if (_busy) return;
        Result = false;
        Close();
    }

    private async void Ok_Click(object? sender, RoutedEventArgs e)
    {
        if (_busy || _service == null) return;
        UnlockRequest request;
        if (UsePhrase.IsChecked == true)
        {
            if (!PhraseBox.IsComplete)
            {
                ShowMessage(L.T("Preencha as 12 palavras de recuperação, na ordem (pastas antigas: as 7 primeiras)."), true);
                PhraseBox.FocusFirst();
                return;
            }
            request = UnlockRequest.WithPhrase(PhraseBox.Text);
        }
        else
        {
            if (string.IsNullOrEmpty(PasswordBox.Text)) { ShowMessage(L.T("Digite a senha."), true); return; }
            request = UnlockRequest.WithPassword(PasswordBox.Text);
        }

        SetBusy(true);
        ShowMessage(L.T("Abrindo a pasta..."), false);
        var progress = new Progress<ProtectionProgress>(p =>
            ShowMessage(p.Total == 0 ? L.T("Abrindo a pasta...") : L.F("Abrindo arquivos... {0}/{1}", p.Done, p.Total), false));

        string? error = null;
        await Busy.Gate.WaitAsync();
        try
        {
            var result = await Task.Run(() => _service.Unlock(_folder, request, progress));
            Unverified = result.Unverified;
            _onUnlocked?.Invoke(); // ainda com a trava: ninguém tranca a pasta entre abrir e registrar
        }
        catch (Exception ex) { error = ex.Message; }
        finally
        {
            Busy.Gate.Release();
            PasswordBox.Text = "";
            PhraseBox.Clear();
        }

        SetBusy(false);
        if (error == null) { Result = true; Close(); return; }
        ShowMessage(error, true);
        if (UsePhrase.IsChecked == true) PhraseBox.FocusFirst(); else PasswordBox.Focus();
    }

    private void ShowMessage(string text, bool isError)
    {
        var key = isError ? "PsDangerBrush" : "PsTextSecondaryBrush";
        if (this.TryFindResource(key, out var brush) && brush is IBrush b) MessageText.Foreground = b;
        MessageText.Text = text;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        OkButton.IsEnabled = CancelButton.IsEnabled = PasswordBox.IsEnabled = PhraseBox.IsEnabled = !busy;
        UsePassword.IsEnabled = UsePhrase.IsEnabled = !busy;
    }
}
