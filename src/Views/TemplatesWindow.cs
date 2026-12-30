using System.Windows;
using System.Windows.Controls;
using ClipFlow.Core;
using ClipFlow.Services;
using Clipboard = System.Windows.Clipboard;

namespace ClipFlow.Views;

public sealed class TemplatesWindow : ThemedWindow
{
    public TemplatesWindow()
    {
        Title = "Templates";
        Width = 720;
        Height = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var list = new ListBox { DisplayMemberPath = nameof(ClipTemplate.Title), Width = 210 };
        list.SetResourceReference(BackgroundProperty, "Surface");
        list.SetResourceReference(ForegroundProperty, "Fg");
        list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "NavItem");
        var title = new TextBox { Margin = new Thickness(0, 4, 0, 8) };
        var body = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var status = Ui.Text("Variables: {date}, {time}, {datetime}, {clipboard} (current clipboard text)", 12, "Muted");

        void Reload(string? select = null)
        {
            list.ItemsSource = App.Db.Templates();
            list.SelectedItem = list.Items.Cast<ClipTemplate>().FirstOrDefault(t => t.Title == select);
        }
        list.SelectionChanged += (_, _) =>
        {
            var template = list.SelectedItem as ClipTemplate;
            title.Text = template?.Title ?? "";
            body.Text = template?.Body ?? "";
        };

        var buttons = new WrapPanel();
        buttons.Children.Add(Ui.Button("\uE8C8", "Copy", () =>
        {
            var current = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            if (PasteService.SetText(TemplateEngine.Expand(body.Text, current, DateTime.Now))) status.Text = "Copied.";
        }, accent: true));
        buttons.Children.Add(Ui.Button("\uE74E", "Save", () =>
        {
            if (string.IsNullOrWhiteSpace(title.Text) || body.Text.Length == 0) { status.Text = "Enter a title and text for the template."; return; }
            App.Db.SaveTemplate(new ClipTemplate((list.SelectedItem as ClipTemplate)?.Id ?? 0, title.Text.Trim(), body.Text));
            Reload(title.Text.Trim());
            status.Text = "Saved.";
        }));
        buttons.Children.Add(Ui.Button("\uE710", "New template", () => { list.SelectedItem = null; title.Clear(); body.Clear(); title.Focus(); }));
        buttons.Children.Add(Ui.Button("\uE74D", "Delete", () =>
        {
            if (list.SelectedItem is not ClipTemplate template || !Dialogs.Confirm($"Delete template '{template.Title}'?", this)) return;
            App.Db.DeleteTemplate(template.Id);
            Reload();
        }));

        var editor = new DockPanel { Margin = new Thickness(12, 0, 0, 0) };
        var label = Ui.Text("Title", 12, "Muted");
        foreach (var (element, dock) in new (FrameworkElement, Dock)[] { (label, Dock.Top), (title, Dock.Top), (buttons, Dock.Bottom), (status, Dock.Bottom) })
        {
            DockPanel.SetDock(element, dock);
            editor.Children.Add(element);
        }
        editor.Children.Add(body);
        var root = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(list, Dock.Left);
        root.Children.Add(list);
        root.Children.Add(editor);
        Content = root;
        Reload();
    }
}
