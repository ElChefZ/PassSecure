using PassSecure2.Core.Localization;
using Avalonia.Controls;
using Avalonia.Media;
using PassSecure2.Core.Security;

namespace PassSecure2.Linux;

/// <summary>Medidor de força usado em toda tela que cria senha (Proteger e Trocar senha).</summary>
public partial class StrengthMeter : UserControl
{
    public StrengthMeter()
    {
        InitializeComponent();
        Update("");
    }

    /// <summary>Liga o medidor a um campo de senha: atualiza a cada tecla.</summary>
    public void Attach(TextBox box)
    {
        box.TextChanged += (_, _) => Update(box.Text ?? "");
        Update(box.Text ?? "");
    }

    private IBrush Brush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Gray;

    public void Update(string pw)
    {
        var bars = new[] { Bar0, Bar1, Bar2, Bar3 };
        var off = Brush("PsNeutralSoftBrush");
        if (pw.Length == 0)
        {
            foreach (var b in bars) b.Background = off;
            StrengthText.Text = "";
            WarningText.IsVisible = false;
            return;
        }
        var r = PasswordStrength.Evaluate(pw);
        var on = Brush(r.Level switch
        {
            PasswordStrength.Level.Fraca => "PsDangerBrush",
            PasswordStrength.Level.Razoavel => "PsWarningBrush",
            PasswordStrength.Level.Forte => "PsAccentBrush",
            _ => "PsSuccessBrush"
        });
        for (int i = 0; i < bars.Length; i++) bars[i].Background = i <= (int)r.Level ? on : off;
        StrengthText.Text = r.Label;
        StrengthText.Foreground = on;
        WarningText.Text = string.Join("\n", r.Warnings);
        WarningText.IsVisible = r.Warnings.Count > 0;
    }

    /// <summary>Senha fraca ou com aviso: pergunta "Usar mesmo assim?". Devolve true para seguir.</summary>
    public static async Task<bool> ConfirmIfPredictable(Window owner, string password)
    {
        var strength = PasswordStrength.Evaluate(password);
        if (strength.Level != PasswordStrength.Level.Fraca && strength.Warnings.Count == 0) return true;
        var parts = new List<string> { L.F("Força da senha: {0}.", strength.Label) };
        parts.AddRange(strength.Warnings);
        parts.Add(L.T("Você pode voltar e trocar, ou usar esta senha mesmo assim."));
        return await MessageDialog.Confirm(owner, L.T("Senha previsível"), string.Join("\n\n", parts), L.T("Usar mesmo assim"));
    }
}
