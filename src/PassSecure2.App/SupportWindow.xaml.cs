using PassSecure2.Core.Localization;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using PassSecure2.Core.About;

namespace PassSecure2.App;

/// <summary>"Apoiar o projeto": endereços de doação (opcional) e link do repositório.</summary>
public partial class SupportWindow : Window
{
    public SupportWindow()
    {
        InitializeComponent();
        CoinList.ItemsSource = SupportInfo.Coins;
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: string address }) return;
        try
        {
            Clipboard.SetText(address);
            CopiedText.Text = L.T("Endereço copiado.");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            CopiedText.Text = L.T("Não foi possível copiar; selecione o endereço e use Ctrl+C.");
        }
        CopiedText.Visibility = Visibility.Visible;
    }

    private void Repo_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(SupportInfo.RepoUrl) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
