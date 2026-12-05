using System.Windows;

namespace PassSecure2.App;

public partial class RecoveryWordsWindow : Window
{
    public RecoveryWordsWindow(string[] words)
    {
        InitializeComponent();
        // Numeradas em duas colunas (1 a 6 | 7 a 12), na ordem em que devem ser digitadas.
        int half = (words.Length + 1) / 2;
        var lines = new List<string>();
        for (int i = 0; i < half; i++)
        {
            var left = $"{i + 1,2}. {words[i]}".PadRight(24);
            var right = i + half < words.Length ? $"{i + half + 1,2}. {words[i + half]}" : "";
            lines.Add((left + right).TrimEnd());
        }
        WordsBox.Text = string.Join("\n", lines);
        Closing += (_, e) => { if (ConfirmCheck.IsChecked != true) e.Cancel = true; };
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
