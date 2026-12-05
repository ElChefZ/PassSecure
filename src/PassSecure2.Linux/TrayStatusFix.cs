using System.Reflection;
using Avalonia.Controls;

namespace PassSecure2.Linux;

/// <summary>
/// Contorna um bug do Avalonia 11.3 na bandeja (StatusNotifierItem): ao definir o texto de dica, ele grava esse
/// texto também em <c>Status</c> e <c>Id</c>. <c>Status</c> só pode ser Active/Passive/NeedsAttention; a barra do
/// Omarchy (Quickshell) não lê o valor, fica com "Passive" e ESCONDE o ícone. Aqui o status volta a "Active" e o Id
/// vira "PassSecure" (fixo, para poder fixar o ícone na barra). Roda de novo sempre que o Avalonia recria o item
/// (por exemplo, quando a barra reinicia). Se uma versão futura do Avalonia mudar esses nomes internos, não faz nada.
/// </summary>
internal static class TrayStatusFix
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly FieldInfo? ImplField = typeof(TrayIcon).GetField("_impl", Any);
    private static FieldInfo? _itemField;
    private static bool _broken;

    public static void Apply(TrayIcon icon)
    {
        if (_broken || ImplField == null) return;
        try
        {
            var impl = ImplField.GetValue(icon);
            if (impl == null) return;
            _itemField ??= impl.GetType().GetField("_statusNotifierItemDbusObj", Any);
            var item = _itemField?.GetValue(impl);
            if (item == null) return; // a barra ainda não apareceu: tenta no próximo ciclo
            var type = item.GetType();
            var status = type.GetProperty("Status", Any);
            if (status == null) { _broken = true; return; }
            if (status.GetValue(item) as string == "Active") return;
            type.GetProperty("Id", Any)?.SetValue(item, "PassSecure");
            status.SetValue(item, "Active");
            type.GetMethod("EmitNewStatus", Any, [typeof(string)])?.Invoke(item, ["Active"]);
            Program.Trace("bandeja: Status corrigido para Active");
        }
        catch (Exception ex)
        {
            _broken = true;
            Program.Trace("bandeja: correção do Status falhou: " + ex.Message);
        }
    }
}
