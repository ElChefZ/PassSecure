using PassSecure2.Core.Localization;
using System.Windows;
using PassSecure2.Core.Security;

namespace PassSecure2.App;

public partial class NewPasswordWindow : Window
{
    public string Password { get; private set; } = "";

    public NewPasswordWindow(string prompt)
    {
        InitializeComponent();
        PromptText.Text = prompt;
        Loaded += (_, _) => PasswordBox.Focus();
        Meter.Attach(PasswordBox);
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var error = PasswordPolicy.Validate(PasswordBox.Password, ConfirmBox.Password);
        if (error != null)
        {
            MessageDialog.Error(this, error, L.T("Senha fora do formato"));
            return;
        }
        if (!StrengthMeter.ConfirmIfPredictable(this, PasswordBox.Password)) return;
        Password = PasswordBox.Password;
        DialogResult = true;
    }
}
