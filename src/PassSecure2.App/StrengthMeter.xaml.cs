using PassSecure2.Core.Localization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PassSecure2.Core.Security;

namespace PassSecure2.App;

/// <summary>Medidor de força usado em toda tela que cria senha (Proteger e Trocar senha).</summary>
public partial class StrengthMeter : UserControl
{
    public StrengthMeter()
    {
        InitializeComponent();
        Update("");
    }

    /// <summary>Liga o medidor a um campo de senha: atualiza a cada tecla.</summary>
    public void Attach(PasswordBox box)
    {
        box.PasswordChanged += (_, _) => Update(box.Password);
        Update(box.Password);
    }

    private Brush Res(string key) => TryFindResource(key) as Brush ?? Brushes.Gray;

    public void Update(string pw)
    {
        var bars = new[] { Bar0, Bar1, Bar2, Bar3 };
        var off = Res("NeutralSoftBrush");
        if (pw.Length == 0)
        {
            foreach (var b in bars) b.Background = off;
            StrengthText.Text = "";
            WarningText.Visibility = Visibility.Collapsed;
            return;
        }
        var r = PasswordStrength.Evaluate(pw);
        var on = Res(r.Level switch
        {
            PasswordStrength.Level.Fraca => "DangerBrush",
            PasswordStrength.Level.Razoavel => "WarningBrush",
            PasswordStrength.Level.Forte => "AccentBrush",
            _ => "SuccessBrush"
        });
        for (int i = 0; i < bars.Length; i++) bars[i].Background = i <= (int)r.Level ? on : off;
        StrengthText.Text = r.Label;
        StrengthText.Foreground = on;
        WarningText.Text = string.Join("\n", r.Warnings);
        WarningText.Visibility = r.Warnings.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Senha fraca ou com aviso: pergunta "Usar mesmo assim?". Devolve true para seguir.</summary>
    public static bool ConfirmIfPredictable(Window owner, string password)
    {
        var strength = PasswordStrength.Evaluate(password);
        if (strength.Level != PasswordStrength.Level.Fraca && strength.Warnings.Count == 0) return true;
        var parts = new List<string> { L.F("Força da senha: {0}.", strength.Label) };
        parts.AddRange(strength.Warnings);
        parts.Add(L.T("Você pode voltar e trocar, ou usar esta senha mesmo assim."));
        return MessageDialog.Confirm(owner, L.T("Senha previsível"), string.Join("\n\n", parts), L.T("Usar mesmo assim"));
    }
}
