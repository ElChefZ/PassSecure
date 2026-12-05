using PassSecure2.Core.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace PassSecure2.Linux;

public enum DialogKind { Info, Warning, Error, Danger }

/// <summary>Avisos, erros e confirmações do app, no visual da marca.</summary>
public partial class MessageDialog : Window, IDialogResult
{
    public bool Result { get; private set; }

    public MessageDialog() : this(DialogKind.Info, "", "", "OK", null) { }

    private MessageDialog(DialogKind kind, string title, string message, string okText, string? cancelText)
    {
        InitializeComponent();
        var (icon, color, soft) = kind switch
        {
            DialogKind.Warning => ("IconWarning", "PsWarningBrush", "PsWarningSoftBrush"),
            DialogKind.Error => ("IconWarning", "PsDangerBrush", "PsDangerSoftBrush"),
            DialogKind.Danger => ("IconShieldSlash", "PsDangerBrush", "PsDangerSoftBrush"),
            _ => ("IconShieldCheck", "PsAccentBrush", "PsAccentSoftBrush"),
        };
        if (this.TryFindResource(icon, out var geometry) && geometry is Geometry g) BadgeIcon.Data = g;
        if (this.TryFindResource(color, out var fg) && fg is IBrush f) BadgeIcon.Foreground = f;
        if (this.TryFindResource(soft, out var bg) && bg is IBrush b) Badge.Background = b;

        TitleText.Text = title;
        MessageText.Text = message;
        OkButton.Content = okText;
        if (kind == DialogKind.Danger) { OkButton.Classes.Remove("primary"); OkButton.Classes.Add("dangerfill"); }
        if (cancelText == null) CancelButton.IsVisible = false;
        else CancelButton.Content = cancelText;
        Opened += (_, _) => OkButton.Focus();
    }

    private void Ok_Click(object? sender, RoutedEventArgs e) { Result = true; Close(); }
    private void Cancel_Click(object? sender, RoutedEventArgs e) { Result = false; Close(); }

    public static Task Info(Window? owner, string message, string? title = null) =>
        Dialogs.ShowAsync(new MessageDialog(DialogKind.Info, title ?? L.T("Pronto"), message, "OK", null), owner);

    public static Task Warn(Window? owner, string message, string? title = null) =>
        Dialogs.ShowAsync(new MessageDialog(DialogKind.Warning, title ?? L.T("Atenção"), message, L.T("Entendi"), null), owner);

    public static Task Error(Window? owner, string message, string? title = null) =>
        Dialogs.ShowAsync(new MessageDialog(DialogKind.Error, title ?? L.T("Não foi possível continuar"), message, "OK", null), owner);

    /// <returns>true se a pessoa confirmou.</returns>
    public static Task<bool> Confirm(Window? owner, string title, string message, string? confirmText = null, bool danger = false) =>
        Dialogs.ShowAsync(new MessageDialog(danger ? DialogKind.Danger : DialogKind.Warning, title, message, confirmText ?? L.T("Continuar"), L.T("Cancelar")), owner);
}
