using PassSecure2.Core.Localization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace PassSecure2.App;

/// <summary>
/// As 12 palavras de recuperação, um campo numerado para cada, na ordem.
/// Pastas protegidas antes da mudança para 12 palavras usam 7: preencher só os 7 primeiros campos também vale.
/// Espaço passa para o próximo campo; colar (ou digitar) várias palavras de uma vez as distribui
/// pelos campos seguintes; Backspace num campo vazio volta para o anterior.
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
                Width = 12,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                Style = TryFindResource("Label") as Style,
            };
            var box = new TextBox { Tag = i, MaxLength = 32, Padding = new Thickness(8, 7, 8, 7) };
            AutomationProperties.SetName(box, L.F("Palavra {0} de {1}", i + 1, WordCount));
            box.PreviewKeyDown += Box_PreviewKeyDown;
            box.TextChanged += Box_TextChanged;
            DataObject.AddPastingHandler(box, Box_Pasting);

            var cell = new DockPanel { Margin = new Thickness(0, 0, 8, 8) };
            DockPanel.SetDock(label, Dock.Left);
            cell.Children.Add(label);
            cell.Children.Add(box);
            Fields.Children.Add(cell);
            _boxes[i] = box;
        }
    }

    /// <summary>As palavras preenchidas, na ordem, separadas por espaço.</summary>
    public string Text => string.Join(' ', _boxes.Select(b => b.Text.Trim()).Where(w => w.Length > 0));

    /// <summary>Todos os campos estão preenchidos?</summary>
    public bool IsComplete
    {
        get
        {
            int filled = _boxes.TakeWhile(b => b.Text.Trim().Length > 0).Count();
            bool restEmpty = _boxes.Skip(filled).All(b => b.Text.Trim().Length == 0);
            return restEmpty && (filled == WordCount || filled == LegacyWordCount);
        }
    }

    public void Clear()
    {
        _updating = true;
        try { foreach (var b in _boxes) b.Clear(); }
        finally { _updating = false; }
    }

    /// <summary>Põe o cursor no primeiro campo vazio.</summary>
    public void FocusFirst()
    {
        var target = _boxes.FirstOrDefault(b => b.Text.Length == 0) ?? _boxes[0];
        target.Focus();
        target.CaretIndex = target.Text.Length;
    }

    private void Box_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var box = (TextBox)sender;
        int index = (int)box.Tag;
        if (e.Key == Key.Space)
        {
            e.Handled = true; // espaço não entra na palavra: passa para o próximo campo
            if (box.Text.Length > 0 && index < WordCount - 1) FocusBox(index + 1);
        }
        else if (e.Key == Key.Back && box.Text.Length == 0 && index > 0)
        {
            e.Handled = true;
            FocusBox(index - 1);
        }
    }

    private void Box_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating) return;
        var box = (TextBox)sender;
        if (box.Text.Any(char.IsWhiteSpace)) Distribute((int)box.Tag, box.Text);
    }

    private void Box_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.DataObject.GetDataPresent(DataFormats.UnicodeText)) return;
        var text = e.DataObject.GetData(DataFormats.UnicodeText) as string ?? "";
        if (!text.Any(char.IsWhiteSpace)) return; // uma palavra só: cola normal
        e.CancelCommand();
        Distribute((int)((TextBox)sender).Tag, text);
    }

    /// <summary>Espalha várias palavras pelos campos, a partir do campo indicado.</summary>
    private void Distribute(int start, string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        _updating = true;
        try
        {
            if (words.Length == 0) { _boxes[start].Clear(); return; }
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
        _boxes[index].CaretIndex = _boxes[index].Text.Length;
    }
}
