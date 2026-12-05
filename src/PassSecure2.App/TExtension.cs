using System.Windows.Markup;
using PassSecure2.Core.Localization;

namespace PassSecure2.App;

/// <summary>Texto traduzido no XAML: <c>Text="{l:T 'Senha'}"</c>. A chave é o texto em português.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string text) => Text = text;

    public string Text { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) => L.T(Text);
}
