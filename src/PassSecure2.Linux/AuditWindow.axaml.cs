using PassSecure2.Core.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PassSecure2.Core.Audit;

namespace PassSecure2.Linux;

public sealed record AuditRow(long Seq, string When, string Event, string Folder, string Details);

public partial class AuditWindow : Window
{
    private static Dictionary<AuditEvent, string> Names => new()
    {
        [AuditEvent.Protect] = L.T("Protegeu"),
        [AuditEvent.Unprotect] = L.T("Removeu a proteção"),
        [AuditEvent.UnlockFailed] = L.T("Tentativa errada"),
        [AuditEvent.Share] = L.T("Compartilhou"),
        [AuditEvent.Revoke] = L.T("Removeu acesso"),
        [AuditEvent.ChangePassword] = L.T("Trocou senha"),
        [AuditEvent.RotateKey] = L.T("Trocou chave"),
        [AuditEvent.MetadataTampered] = L.T("ALERTA: adulteração detectada"),
        [AuditEvent.AddFiles] = L.T("Protegeu arquivos novos"),
        [AuditEvent.Unlock] = L.T("Abriu a pasta"),
        [AuditEvent.Seal] = L.T("Trancou (automático)"),
    };

    public AuditWindow() { InitializeComponent(); }

    public AuditWindow(AuditVerification verification)
    {
        InitializeComponent();
        StatusText.Text = verification.IsValid
            ? L.F("Registro íntegro: {0} evento(s). Cada evento é assinado por este aparelho.", verification.Entries.Count)
            : L.F("ATENÇÃO: o registro foi alterado a partir do evento #{0}. Eventos depois dele não são confiáveis.", verification.FirstInvalidSeq);
        Rows.ItemsSource = verification.Entries
            .Select(e => new AuditRow(e.Seq, L.FormatDateTime(e.TimeUtc.ToLocalTime()),
                Names.GetValueOrDefault(e.Event, e.Event.ToString()), e.Folder, e.Details))
            .Reverse()
            .ToList();
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();
}
