using System.Windows;
using System.Windows.Controls;
using ClipFlow.Core;
using ClipFlow.Services;

namespace ClipFlow.Views;

public sealed class MultiPasteWindow : ThemedWindow
{
    public MultiPasteWindow(List<ClipItem> items)
    {
        Title = "Multi Paste";
        Width = 520;
        Height = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var list = new ListBox { HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch };
        list.SetResourceReference(BackgroundProperty, "Surface");
        list.SetResourceReference(ForegroundProperty, "Fg");
        list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "NavItem");

        void Fill(int select)
        {
            list.Items.Clear();
            for (var i = 0; i < items.Count; i++)
            {
                var line = items[i].Preview.ReplaceLineEndings(" ");
                list.Items.Add($"{i + 1}.  {(line.Length > 60 ? line[..60] + "…" : line)}");
            }
            list.SelectedIndex = select;
        }
        void Move(int step)
        {
            var from = list.SelectedIndex;
            var to = from + step;
            if (from < 0 || to < 0 || to >= items.Count) return;
            (items[from], items[to]) = (items[to], items[from]);
            Fill(to);
        }

        var buttons = new WrapPanel();
        buttons.Children.Add(Ui.Button("\uE70E", "بالا", () => Move(-1)));
        buttons.Children.Add(Ui.Button("\uE70D", "پایین", () => Move(1)));
        buttons.Children.Add(Ui.Button("\uE77F", "پیست پشت سر هم", async () =>
        {
            PasteQueue.Load(items);
            var target = ForegroundTracker.LastExternal;
            Close();
            await PasteQueue.PasteAllAsync(target);
        }, "همه‌ی موارد در برنامه‌ی قبلی پیست شوند", accent: true));
        buttons.Children.Add(Ui.Button("\uE893", "صف پیست", () => { PasteQueue.Load(items); Close(); },
            "هر بار فشردن میانبر «مورد بعدی» یک مورد را پیست می‌کند"));
        buttons.Children.Add(Ui.Button("\uE8C8", "کپی یکجا", () =>
        {
            PasteService.SetText(string.Join(Environment.NewLine, items.Where(i => i.Kind != ClipKind.Image).Select(i => i.Text)));
            Close();
        }));

        var root = new DockPanel { Margin = new Thickness(14) };
        var hint = Ui.Text("ترتیب دلخواه را بچینید.", 12, "Muted");
        DockPanel.SetDock(hint, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(hint);
        root.Children.Add(buttons);
        root.Children.Add(list);
        Content = root;
        Fill(0);
    }
}
