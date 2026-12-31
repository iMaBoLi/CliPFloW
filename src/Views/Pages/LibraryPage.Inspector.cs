using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClipFlow.Core;
using ClipFlow.Services;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace ClipFlow.Views.Pages;

/// <summary>The right side: what the selection is and everything that can be done with it.</summary>
internal sealed partial class LibraryPage
{
    private readonly StackPanel _facts = new();
    private readonly Grid _content = new();
    private readonly StackPanel _buttons = new();
    private long _shownId;

    private FrameworkElement BuildInspector()
    {
        var grid = new Grid { Margin = new Thickness(14, 12, 10, 8) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 90 });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.3, GridUnitType.Star) });
        grid.Children.Add(_facts);
        Grid.SetRow(_content, 1);
        _content.Margin = new Thickness(0, 10, 0, 10);
        grid.Children.Add(_content);
        var actions = Ui.Scroll(_buttons);
        Grid.SetRow(actions, 2);
        grid.Children.Add(actions);
        var host = new Border { Child = grid, BorderThickness = new Thickness(1, 0, 0, 0) };
        host.SetResourceReference(Border.BackgroundProperty, "Surface");
        host.SetResourceReference(Border.BorderBrushProperty, "Line");
        return host;
    }

    private void Inspect()
    {
        var selected = Selected;
        var single = selected.Count == 1 ? selected[0] : null;
        _facts.Children.Clear();
        _content.Children.Clear();
        _buttons.Children.Clear();
        if (selected.Count == 0)
        {
            _content.Children.Add(Ui.Empty("\uE7C3", "Nothing selected", "Select a row to see it here."));
            return;
        }

        if (single != null)
        {
            var title = Ui.Title(ItemView.KindName(single.Kind), 17);
            title.SetResourceReference(TextBlock.ForegroundProperty, "Kind" + single.Kind);
            _facts.Children.Add(title);
            var parts = new[]
            {
                ItemView.Stamp(single.CreatedAt), single.SourceApp,
                single.Kind is ClipKind.Image or ClipKind.File ? "" : $"{single.Text.Length:N0} characters",
                $"used {single.UseCount} times"
            };
            _facts.Children.Add(Ui.Text(string.Join("   ", parts.Where(p => p.Length > 0)), 11.5, "Muted"));
            var tags = App.Db.Collections.Where(c => single.Collections.Contains(c.Id)).Select(c => c.Name).Concat(new[] { single.Category }.Where(c => c.Length > 0)).ToList();
            if (tags.Count > 0) _facts.Children.Add(Ui.Text("In " + string.Join(", ", tags), 11.5, "Muted"));
            _content.Children.Add(Preview(single));
            if (single.Id != _shownId) Motion.Enter(_content, 6, 140);
            _shownId = single.Id;
        }
        else
        {
            _facts.Children.Add(Ui.Title($"{selected.Count} items selected", 17));
            _content.Children.Add(Box(string.Join(Environment.NewLine + Environment.NewLine, selected.Take(20).Select(i => i.Preview)), false));
        }

        var group = -1;
        foreach (var action in Actions.Where(a => a.Can(selected)))
        {
            if (group >= 0 && action.Group != group)
            {
                var line = new Border { Height = 1, Margin = new Thickness(8, 4, 8, 4) };
                line.SetResourceReference(Border.BackgroundProperty, "Line");
                _buttons.Children.Add(line);
            }
            group = action.Group;
            _buttons.Children.Add(Ui.Row(action.Glyph, action.Title, action.Keys, () => Run(action), action.Title == "Delete" ? "Danger" : null));
        }
    }

    private static TextBox Box(string text, bool code)
    {
        var box = new TextBox { Text = text, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        box.SetResourceReference(Control.BackgroundProperty, "Bg");
        if (code) box.SetResourceReference(Control.FontFamilyProperty, "CodeFont");
        return box;
    }

    private static UIElement Preview(ClipItem item)
    {
        var image = item.Kind switch
        {
            ClipKind.Image => PasteService.LoadImage(item, 0),
            ClipKind.File => FilePreview.Image(item.Files),
            _ => null
        };
        if (image != null) return Ui.Scroll(new System.Windows.Controls.Image { Source = image, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly });
        if (PanelLogic.ColorOf(item.Text) is { } color)
        {
            var panel = new DockPanel();
            var name = panel.Docked(Ui.Text(color, 16, "Fg", true), Dock.Bottom);
            name.Margin = new Thickness(0, 8, 0, 0);
            panel.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)) });
            return panel;
        }
        return Box(item.Kind == ClipKind.File ? FilePreview.Describe(item.Files) : item.Text, item.Kind == ClipKind.Code);
    }
}
