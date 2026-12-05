using PassSecure2.Core.Localization;
using System.Windows;
using PassSecure2.Core.Audit;

namespace PassSecure2.App;

public partial class AuditWindow : Window
{
    private static Dictionary<AuditEvent, string> Names => new()
    {
        [AuditEvent.Protect] = L.T("Protegeu"),
        [AuditEvent.Unprotect] = L.T("Desprotegeu"),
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

    public AuditWindow(AuditVerification verification)
    {
        InitializeComponent();
        StatusText.Text = verification.IsValid
            ? L.F("Registro íntegro: {0} evento(s). Cada evento é assinado por este aparelho.", verification.Entries.Count)
            : L.F("ATENÇÃO: o registro foi alterado a partir do evento #{0}. Eventos depois dele não são confiáveis.", verification.FirstInvalidSeq);
        Grid.ItemsSource = verification.Entries
            .Select(e => new
            {
                e.Seq,
                When = L.FormatDateTime(e.TimeUtc.ToLocalTime()),
                Event = Names.GetValueOrDefault(e.Event, e.Event.ToString()),
                e.Folder,
                e.Details,
            })
            .Reverse()
            .ToList();
    }
}
