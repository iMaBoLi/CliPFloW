using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClipFlow.Core;
using ClipFlow.Services;
using Clipboard = System.Windows.Clipboard;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClipFlow.Views.Pages;

/// <summary>Reusable texts with variables, a live preview and one-click paste.</summary>
internal sealed class SnippetsPage : Page
{
    private readonly Grid _root = new() { Margin = new Thickness(16, 12, 16, 12) };
    private readonly ListBox _list = new() { DisplayMemberPath = nameof(ClipTemplate.Title), BorderThickness = new Thickness(0), Background = System.Windows.Media.Brushes.Transparent };
    private readonly TextBox _title = new() { FontSize = 16 };
    private readonly TextBox _body = new() { AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBlock _preview = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _status = Ui.Text("", 12, "Muted");
    private long _editing;
    private bool _loading, _dirty;

    public SnippetsPage(MainWindow shell) : base(shell)
    {
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        _root.ColumnDefinitions.Add(new ColumnDefinition());

        var left = new DockPanel { Margin = new Thickness(0, 0, 14, 0) };
        left.Docked(Ui.Title("Snippets"), Dock.Top);
        var add = left.Docked(Ui.Button("\uE710", "New snippet", New, accent: true), Dock.Top);
        add.Margin = new Thickness(0, 10, 0, 8);
        _list.SetResourceReference(Control.ForegroundProperty, "Fg");
        _list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "NavItem");
        _list.SelectionChanged += (_, _) => { if (!_loading && _list.SelectedItem is ClipTemplate t) Edit(t); };
        left.Children.Add(_list);
        _root.Children.Add(left);

        var editor = new DockPanel();
        Grid.SetColumn(editor, 1);
        System.Windows.Automation.AutomationProperties.SetName(_title, "Snippet title");
        System.Windows.Automation.AutomationProperties.SetName(_body, "Snippet text");
        editor.Docked(Ui.Text("Title", 12, "Muted"), Dock.Top);
        editor.Docked(_title, Dock.Top).Margin = new Thickness(0, 4, 0, 8);

        var variables = editor.Docked(new WrapPanel(), Dock.Top);
        variables.Children.Add(Ui.Text("Insert", 12, "Muted"));
        foreach (var variable in new[] { "{date}", "{time}", "{datetime}", "{clipboard}" })
        {
            var chip = Ui.Button("\uE710", variable, () =>
            {
                var at = _body.SelectionStart;
                _body.SelectedText = variable;
                _body.Select(at + variable.Length, 0);
                _body.Focus();
            }, $"Insert {variable}");
            chip.FontSize = 12;
            variables.Children.Add(chip);
        }

        var buttons = editor.Docked(new WrapPanel(), Dock.Bottom);
        buttons.Children.Add(Ui.Button("\uE8C8", "Copy", () => { if (PasteService.SetText(Expanded())) Shell.Notify("Copied"); }, accent: true));
        buttons.Children.Add(Ui.Button("\uE77F", "Paste into previous app", async () =>
        {
            var text = Expanded();
            var target = ForegroundTracker.LastExternal;
            Shell.Dismiss();
            await PasteService.PasteTextAsync(text, target);
        }));
        buttons.Children.Add(Ui.Button("\uE74E", "Save", Save, "Save (Ctrl+S)"));
        buttons.Children.Add(Ui.Button("\uE74D", "Delete", Delete, style: "Ghost"));
        editor.Docked(_status, Dock.Bottom);

        var scroll = Ui.Scroll(_preview);
        scroll.MaxHeight = 110;
        var card = new StackPanel();
        card.Children.Add(Ui.Text("Preview", 12, "Muted"));
        card.Children.Add(scroll);
        editor.Docked(Ui.Card(card, 10), Dock.Bottom).Margin = new Thickness(0, 8, 0, 6);
        editor.Children.Add(_body);
        _root.Children.Add(editor);

        _title.TextChanged += (_, _) => Touched();
        _body.TextChanged += (_, _) => Touched();
    }

    public override FrameworkElement View => _root;

    public override void Shown() => Reload();

    private void Reload()
    {
        _loading = true;
        var templates = App.Db.Templates().ToList();
        _list.ItemsSource = templates;
        var current = templates.FirstOrDefault(t => t.Id == _editing);
        _list.SelectedItem = current;
        _loading = false;
        if (_dirty) return; // keep what is being typed
        if (current != null) Edit(current);
        else if (templates.Count > 0) _list.SelectedIndex = 0;
        else New();
    }

    private void Edit(ClipTemplate template)
    {
        _loading = true;
        _editing = template.Id;
        _title.Text = template.Title;
        _body.Text = template.Body;
        _loading = false;
        _dirty = false;
        _status.Text = "";
        Preview();
    }

    private void New()
    {
        _list.SelectedItem = null;
        Edit(new ClipTemplate(0, "", ""));
        _title.Focus();
    }

    private void Touched()
    {
        if (_loading) return;
        _dirty = true;
        _status.Text = "Unsaved changes";
        Preview();
    }

    private string Expanded()
    {
        var current = "";
        try { if (Clipboard.ContainsText()) current = Clipboard.GetText(); }
        catch (System.Runtime.InteropServices.COMException ex) { App.Log(ex); }
        return TemplateEngine.Expand(_body.Text, current, DateTime.Now);
    }

    private void Preview() => _preview.Text = _body.Text.Length == 0 ? "Type a text above to see what will be pasted." : Expanded();

    private void Save()
    {
        if (string.IsNullOrWhiteSpace(_title.Text) || _body.Text.Length == 0) { _status.Text = "Enter a title and text first."; return; }
        App.Db.SaveTemplate(new ClipTemplate(_editing, _title.Text.Trim(), _body.Text));
        if (_editing == 0) _editing = App.Db.Templates().Where(t => t.Title == _title.Text.Trim()).Select(t => t.Id).DefaultIfEmpty(0).Max();
        _dirty = false;
        Reload();
        Shell.Notify("Snippet saved");
    }

    private void Delete()
    {
        if (_editing == 0 || !Dialogs.Confirm($"Delete snippet '{_title.Text}'?", Shell)) return;
        App.Db.DeleteTemplate(_editing);
        _editing = 0;
        _dirty = false;
        Reload();
    }

    public override bool Key(KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control || e.Key != System.Windows.Input.Key.S) return false;
        Save();
        return true;
    }
}
