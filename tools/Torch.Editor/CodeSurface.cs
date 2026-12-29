using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

internal sealed partial class CodeSurface : DockPanel
{
    private readonly RichTextBox editor = new()
    {
        Background = Color("#191B20"), Foreground = Color("#DCE1E9"), CaretBrush = Brushes.White,
        FontFamily = new("Cascadia Mono, Consolas"), FontSize = 13, BorderThickness = new(0),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        Padding = new(10), IsDocumentEnabled = false
    };
    private readonly ComboBox symbols = new() { Width = 160, Margin = new(3), IsEditable = false, ToolTip = "Navigate to symbol" };
    private readonly TextBox find = new() { Width = 120, Margin = new(3), ToolTip = "Find text" };
    private readonly DispatcherTimer delay = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private bool updating;
    public event Action? Edited;
    public event Action<string, int>? ActionRequested;
    public string TextValue => Read();
    public int CaretOffset => new TextRange(editor.Document.ContentStart, editor.CaretPosition).Text.Replace("\r\n", "\n").Length;
    [GeneratedRegex(@"//[^\n]*|/\*[\s\S]*?\*/|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|\b(?:using|namespace|class|public|private|protected|sealed|override|new|return|void|float|int|double|bool|string|var|if|else|for|foreach|while|static|readonly|uniform|in|out|vec[234]|vec4|sampler2D|true|false|null|struct|enum|record|async|await)\b|\b\d+(?:\.\d+)?\b")]
    private static partial Regex Tokens();
    [GeneratedRegex(@"\b(?:class|struct|interface|enum|record|(?:void|float|int|bool|string|double)\s+)\s*(\w+)")]
    private static partial Regex Symbols();
    public CodeSurface(string text,bool csharp=true)
    {
        var tools = new WrapPanel { Margin=new(8,3,8,7) };
        tools.Children.Add(Text("Symbols", 11, "#A0A6B1")); tools.Children.Add(symbols);
        tools.Children.Add(find);
        tools.Children.Add(Button("Find", Find));
        if(csharp)
        {
        tools.Children.Add(Button("Definition", () => ActionRequested?.Invoke("definition", CaretOffset)));
        tools.Children.Add(Button("Rename", () => ActionRequested?.Invoke("rename", CaretOffset)));
        tools.Children.Add(Button("Diagnostics", () => ActionRequested?.Invoke("diagnostics", CaretOffset)));
        }
        var replace=new TextBox { Width=108,Margin=new(3),ToolTip="Replace with" };
        tools.Children.Add(replace);
        tools.Children.Add(Button("Replace all",()=>
        {
            if(find.Text.Length>0) ReplaceText(Read().Replace(find.Text,replace.Text,StringComparison.OrdinalIgnoreCase));
        }));
        DockPanel.SetDock(tools, Dock.Top); Children.Add(tools);
        var status=Text("",11,"#A6B4C7"); status.Margin=new(12,5,8,5); DockPanel.SetDock(status,Dock.Bottom); Children.Add(status);
        void Report()
        {
            var before=Read()[..Math.Min(CaretOffset,Read().Length)];
            status.Text=$"{(csharp?"C#":"GLSL")}     ·     Ln {before.Count(c=>c=='\n')+1}     Col {before.Length-before.LastIndexOf('\n')}     ·     Ctrl+F  Find";
        }
        editor.SelectionChanged+=(_,_)=>{if(!updating) Report();};
        editor.AcceptsTab=true;
        Children.Add(editor);
        SetText(text); Report();
        symbols.SelectionChanged += (_, _) =>
        {
            if (symbols.SelectedItem is string symbol) SelectText(symbol, 0);
        };
        find.KeyDown += (_, e) => { if (e.Key == WpfKey.Enter) Find(); };
        editor.TextChanged += (_, _) =>
        {
            if (updating) return;
            Edited?.Invoke(); delay.Stop(); delay.Start();
        };
        delay.Tick += (_, _) => { delay.Stop(); Highlight(); };
        editor.PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == WpfKey.F) { find.Focus(); find.SelectAll(); e.Handled = true; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == WpfKey.Space)
            {
                ActionRequested?.Invoke("complete", CaretOffset); e.Handled = true;
            }
            if (e.Key == WpfKey.F12) { ActionRequested?.Invoke("definition", CaretOffset); e.Handled = true; }
            if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == WpfKey.R)
            { ActionRequested?.Invoke("rename", CaretOffset); e.Handled = true; }
        };
    }
    private string Read()
    {
        var text = new TextRange(editor.Document.ContentStart, editor.Document.ContentEnd).Text;
        if (text.EndsWith("\r\n", StringComparison.Ordinal)) text = text[..^2];
        return text.Replace("\r\n", "\n");
    }
    public void SetText(string text)
    {
        updating = true;
        editor.Document = new FlowDocument(new Paragraph(new Run(text)) { Margin = new(0) })
        { PagePadding = new(0), TextAlignment = TextAlignment.Left };
        Highlight(); updating = false;
    }
    public void ReplaceText(string text)
    {
        SetText(text); Edited?.Invoke();
    }
    public void SelectPosition(int start, int length = 0)
    {
        var a = At(editor.Document.ContentStart, Math.Clamp(start, 0, Read().Length));
        var b = At(editor.Document.ContentStart, Math.Clamp(start + length, 0, Read().Length));
        if (a is null || b is null) return;
        editor.Selection.Select(a, b); editor.Focus(); editor.ScrollToVerticalOffset(Math.Max(0, a.GetCharacterRect(LogicalDirection.Forward).Top + editor.VerticalOffset - 40));
    }
    public void ReplaceSpan(int start, int length, string value)
    {
        var text = Read();
        if (start < 0 || start + length > text.Length) return;
        ReplaceText(text.Remove(start, length).Insert(start, value));
        SelectPosition(start + value.Length);
    }
    public void ShowCompletions(IReadOnlyList<(string Label, string Text, int Start, int Length)> items)
    {
        if (items.Count == 0) return;
        var menu = new ContextMenu { PlacementTarget = editor, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        foreach (var item in items)
        {
            var entry = new MenuItem { Header = item.Label };
            entry.Click += (_, _) => ReplaceSpan(item.Start, item.Length, item.Text);
            menu.Items.Add(entry);
        }
        menu.IsOpen = true;
    }
    private static TextPointer? At(TextPointer start, int count)
    {
        var p = start;
        while (count > 0 && p is not null)
        {
            if (p.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text)
            {
                var length = p.GetTextRunLength(LogicalDirection.Forward);
                if (count <= length) return p.GetPositionAtOffset(count);
                count -= length;
            }
            p = p.GetNextContextPosition(LogicalDirection.Forward);
        }
        return p;
    }
    private void Highlight()
    {
        var text = Read();
        var caret = new TextRange(editor.Document.ContentStart, editor.CaretPosition).Text.Replace("\r\n", "\n").Length;
        updating = true;
        try
        {
            var all = new TextRange(editor.Document.ContentStart, editor.Document.ContentEnd);
            all.ApplyPropertyValue(TextElement.ForegroundProperty, Color("#DCE1E9"));
            foreach (Match match in Tokens().Matches(text).Take(1000))
            {
                var a = At(editor.Document.ContentStart, match.Index);
                var b = At(editor.Document.ContentStart, match.Index + match.Length);
                if (a is null || b is null) continue;
                var token = match.Value;
                var color = token.StartsWith("//") || token.StartsWith("/*") ? "#83A58A" :
                    token.StartsWith('"') || token.StartsWith('\'') ? "#E3AE84" :
                    char.IsDigit(token[0]) ? "#B7C991" : "#91B5EA";
                new TextRange(a, b).ApplyPropertyValue(TextElement.ForegroundProperty, Color(color));
            }
            var pos = At(editor.Document.ContentStart, Math.Min(caret, text.Length));
            if (pos is not null) editor.CaretPosition = pos;
            symbols.ItemsSource = Symbols().Matches(text).Select(m => m.Groups[1].Value).Distinct().ToArray();
        }
        finally { updating = false; }
    }
    private void Find()
    {
        if (find.Text.Length == 0) return;
        var start=Math.Min(Read().Length,CaretOffset);
        SelectText(find.Text,Read().IndexOf(find.Text,start,StringComparison.OrdinalIgnoreCase)<0 ? 0 : start);
    }
    private void SelectText(string text, int start)
    {
        var index = Read().IndexOf(text, start, StringComparison.OrdinalIgnoreCase);
        if (index < 0) return;
        var a = At(editor.Document.ContentStart, index);
        var b = At(editor.Document.ContentStart, index + text.Length);
        if (a is null || b is null) return;
        editor.Selection.Select(a, b); editor.Focus(); a.Paragraph?.BringIntoView();
    }
}
