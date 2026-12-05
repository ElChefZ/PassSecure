using System.Windows;
using PassSecure2.Core.Audit;

namespace PassSecure2.App;

public partial class AuditWindow : Window
{
    private static readonly Dictionary<AuditEvent, string> Names = new()
    {
        [AuditEvent.Protect] = "Protegeu",
        [AuditEvent.Unprotect] = "Desprotegeu",
        [AuditEvent.UnlockFailed] = "Tentativa errada",
        [AuditEvent.Share] = "Compartilhou",
        [AuditEvent.Revoke] = "Removeu acesso",
        [AuditEvent.ChangePassword] = "Trocou senha",
        [AuditEvent.RotateKey] = "Trocou chave",
        [AuditEvent.MetadataTampered] = "ALERTA: adulteração detectada",
        [AuditEvent.AddFiles] = "Protegeu arquivos novos",
        [AuditEvent.Unlock] = "Abriu a pasta",
        [AuditEvent.Seal] = "Trancou (automático)",
    };

    public AuditWindow(AuditVerification verification)
    {
        InitializeComponent();
        StatusText.Text = verification.IsValid
            ? $"Registro íntegro: {verification.Entries.Count} evento(s). Cada evento é assinado por este aparelho."
            : $"ATENÇÃO: o registro foi alterado a partir do evento #{verification.FirstInvalidSeq}. Eventos depois dele não são confiáveis.";
        Grid.ItemsSource = verification.Entries
            .Select(e => new
            {
                e.Seq,
                When = e.TimeUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"),
                Event = Names.GetValueOrDefault(e.Event, e.Event.ToString()),
                e.Folder,
                e.Details,
            })
            .Reverse()
            .ToList();
    }
}
