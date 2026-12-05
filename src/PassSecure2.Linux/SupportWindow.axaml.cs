using PassSecure2.Core.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PassSecure2.Core.About;

namespace PassSecure2.Linux;

/// <summary>"Apoiar o projeto": endereços de doação (opcional) e link do repositório.</summary>
public partial class SupportWindow : Window
{
    public SupportWindow()
    {
        InitializeComponent();
        CoinList.ItemsSource = SupportInfo.Coins;
    }

    private async void Copy_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string address }) return;
        var clipboard = Clipboard;
        if (clipboard != null)
        {
            await clipboard.SetTextAsync(address);
            CopiedText.Text = L.T("Endereço copiado.");
        }
        else CopiedText.Text = L.T("Não foi possível copiar; selecione o endereço e use Ctrl+C.");
        CopiedText.IsVisible = true;
    }

    private void Repo_Click(object? sender, RoutedEventArgs e) => SystemTools.Launch("xdg-open", SupportInfo.RepoUrl);

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();
}
