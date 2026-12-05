using PassSecure2.Core.Localization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace PassSecure2.Linux;

/// <summary>
/// As 12 palavras de recuperação, um campo numerado para cada, na ordem. Pastas protegidas antes da mudança
/// para 12 palavras usam 7: preencher só os 7 primeiros campos também vale.
/// Espaço passa para o próximo campo; colar várias palavras de uma vez as distribui pelos campos seguintes;
/// Backspace num campo vazio volta para o anterior.
/// </summary>
public partial class PhraseInput : UserControl
{
    public const int WordCount = 12;
    public const int LegacyWordCount = 7;
    private readonly TextBox[] _boxes = new TextBox[WordCount];
    private bool _updating;

    public PhraseInput()
    {
        InitializeComponent();
        for (int i = 0; i < WordCount; i++)
        {
            var label = new TextBlock
            {
                Text = (i + 1).ToString(),
                Width = 18,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
            };
            label.Classes.Add("label");
            var box = new TextBox { Tag = i, MaxLength = 32, Padding = new Thickness(8, 7, 8, 7) };
            AutomationProperties.SetName(box, L.F("Palavra {0} de {1}", i + 1, WordCount));
            box.AddHandler(KeyDownEvent, Box_KeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            box.PropertyChanged += Box_PropertyChanged;

            var cell = new DockPanel { Margin = new Thickness(0, 0, 8, 8) };
            DockPanel.SetDock(label, Dock.Left);
            cell.Children.Add(label);
            cell.Children.Add(box);
            Fields.Children.Add(cell);
            _boxes[i] = box;
        }
    }

    /// <summary>As palavras preenchidas, na ordem, separadas por espaço.</summary>
    public string Text => string.Join(' ', _boxes.Select(b => (b.Text ?? "").Trim()).Where(w => w.Length > 0));

    /// <summary>Preenchido por completo: as 12 palavras, ou só as 7 primeiras (pastas antigas), sem buracos.</summary>
    public bool IsComplete
    {
        get
        {
            int filled = _boxes.TakeWhile(b => (b.Text ?? "").Trim().Length > 0).Count();
            bool restEmpty = _boxes.Skip(filled).All(b => (b.Text ?? "").Trim().Length == 0);
            return restEmpty && (filled == WordCount || filled == LegacyWordCount);
        }
    }

    public void Clear()
    {
        _updating = true;
        try { foreach (var b in _boxes) b.Text = ""; }
        finally { _updating = false; }
    }

    public void FocusFirst()
    {
        var target = _boxes.FirstOrDefault(b => string.IsNullOrEmpty(b.Text)) ?? _boxes[0];
        target.Focus();
        target.CaretIndex = (target.Text ?? "").Length;
    }

    private void Box_KeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox box) return;
        int index = (int)box.Tag!;
        var text = box.Text ?? "";
        if (e.Key == Key.Space)
        {
            e.Handled = true; // espaço não entra na palavra: passa para o próximo campo
            if (text.Length > 0 && index < WordCount - 1) FocusBox(index + 1);
        }
        else if (e.Key == Key.Back && text.Length == 0 && index > 0)
        {
            e.Handled = true;
            FocusBox(index - 1);
        }
    }

    // Colar (ou digitar) várias palavras num campo: espalha pelos campos seguintes.
    private void Box_PropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (_updating || e.Property != TextBox.TextProperty || sender is not TextBox box) return;
        var text = box.Text ?? "";
        if (text.Any(char.IsWhiteSpace)) Distribute((int)box.Tag!, text);
    }

    private void Distribute(int start, string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        _updating = true;
        try
        {
            if (words.Length == 0) { _boxes[start].Text = ""; return; }
            int last = start;
            for (int k = 0; k < words.Length && start + k < WordCount; k++)
            {
                last = start + k;
                _boxes[last].Text = words[k];
            }
            FocusBox(Math.Min(last + 1, WordCount - 1));
        }
        finally { _updating = false; }
    }

    private void FocusBox(int index)
    {
        _boxes[index].Focus();
        _boxes[index].CaretIndex = (_boxes[index].Text ?? "").Length;
    }
}
