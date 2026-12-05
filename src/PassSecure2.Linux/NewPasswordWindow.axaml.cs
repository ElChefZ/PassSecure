using PassSecure2.Core.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PassSecure2.Core.Security;

namespace PassSecure2.Linux;

public partial class NewPasswordWindow : Window, IDialogResult
{
    public bool Result { get; private set; }
    public string Password { get; private set; } = "";

    public NewPasswordWindow() : this(L.T("Nova senha da pasta:")) { }

    public NewPasswordWindow(string prompt)
    {
        InitializeComponent();
        PromptText.Text = prompt;
        Opened += (_, _) => PasswordBox.Focus();
        Meter.Attach(PasswordBox);
    }

    private async void Ok_Click(object? sender, RoutedEventArgs e)
    {
        var error = PasswordPolicy.Validate(PasswordBox.Text ?? "", ConfirmBox.Text ?? "");
        if (error != null)
        {
            await MessageDialog.Error(this, error, L.T("Senha fora do formato"));
            return;
        }
        if (!await StrengthMeter.ConfirmIfPredictable(this, PasswordBox.Text!)) return;
        Password = PasswordBox.Text!;
        Result = true;
        Close();
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e) { Result = false; Close(); }
}
