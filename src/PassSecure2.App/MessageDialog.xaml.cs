using PassSecure2.Core.Localization;
using System.Windows;
using System.Windows.Media;

namespace PassSecure2.App;

public enum DialogKind { Info, Warning, Error, Danger }

/// <summary>Avisos, erros e confirmações do app, no visual da marca (no lugar das caixas padrão do Windows).</summary>
public partial class MessageDialog : Window
{
    private MessageDialog(Window? owner, DialogKind kind, string title, string message, string okText, string? cancelText)
    {
        InitializeComponent();
        if (owner != null && owner.IsVisible) Owner = owner;
        else { WindowStartupLocation = WindowStartupLocation.CenterScreen; ShowInTaskbar = true; }

        var (icon, color, soft) = kind switch
        {
            DialogKind.Warning => ("IconWarning", "WarningBrush", "WarningSoftBrush"),
            DialogKind.Error => ("IconWarning", "DangerBrush", "DangerSoftBrush"),
            DialogKind.Danger => ("IconShieldSlash", "DangerBrush", "DangerSoftBrush"),
            _ => ("IconShieldCheck", "AccentBrush", "AccentSoftBrush"),
        };
        BadgeIcon.Data = (Geometry)FindResource(icon);
        BadgeIcon.Fill = (Brush)FindResource(color);
        Badge.Background = (Brush)FindResource(soft);

        TitleText.Text = title;
        MessageText.Text = message;
        OkButton.Content = okText;
        if (kind == DialogKind.Danger)
        {
            // A ação que não tem volta fica em vermelho.
            OkButton.Background = OkButton.BorderBrush = (Brush)FindResource("DangerBrush");
        }
        if (cancelText == null)
        {
            CancelButton.Visibility = Visibility.Collapsed;
            OkButton.IsCancel = true; // Esc também fecha
        }
        else
        {
            CancelButton.Content = cancelText;
        }
        Loaded += (_, _) => { Activate(); OkButton.Focus(); };
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    public static void Info(Window? owner, string message, string? title = null) =>
        new MessageDialog(owner, DialogKind.Info, title ?? L.T("Pronto"), message, "OK", null).ShowDialog();

    public static void Warn(Window? owner, string message, string? title = null) =>
        new MessageDialog(owner, DialogKind.Warning, title ?? L.T("Atenção"), message, L.T("Entendi"), null).ShowDialog();

    public static void Error(Window? owner, string message, string? title = null) =>
        new MessageDialog(owner, DialogKind.Error, title ?? L.T("Não foi possível continuar"), message, "OK", null).ShowDialog();

    /// <returns>true se a pessoa confirmou.</returns>
    public static bool Confirm(Window? owner, string title, string message, string? confirmText = null, bool danger = false) =>
        new MessageDialog(owner, danger ? DialogKind.Danger : DialogKind.Warning, title, message, confirmText ?? L.T("Continuar"), L.T("Cancelar")).ShowDialog() == true;
}
