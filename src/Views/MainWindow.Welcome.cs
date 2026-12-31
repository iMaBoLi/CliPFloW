using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClipFlow.Services;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views;

/// <summary>Three short steps on first launch.</summary>
public sealed partial class MainWindow
{
    private void ShowWelcome()
    {
        var step = 0;
        var body = new StackPanel { MinHeight = 250 };
        var dots = Ui.Text("", 12, "Primary");
        var buttons = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };

        void Finish()
        {
            App.Settings.Onboarded = true;
            App.Settings.Save();
            CloseOverlay();
        }

        void Heading(string title, string text)
        {
            body.Children.Add(Ui.Title(title));
            var block = Ui.Text(text, 13.5, "Muted");
            block.Margin = new Thickness(0, 6, 0, 14);
            body.Children.Add(block);
        }

        void Toggle(string label, bool value, Action<bool> change)
        {
            var box = new CheckBox { Content = label, IsChecked = value };
            box.Click += (_, _) => { change(box.IsChecked == true); App.Settings.Save(); };
            body.Children.Add(box);
        }

        void Draw()
        {
            body.Children.Clear();
            buttons.Children.Clear();
            if (step == 0)
            {
                var logo = Logo.Create(44);
                logo.HorizontalAlignment = HorizontalAlignment.Left;
                logo.Margin = new Thickness(0, 0, 0, 12);
                body.Children.Add(logo);
                Heading("Everything you copy, kept", "Copy as usual. ClipFlow records it in the background and brings it back where you are typing.");
                body.Children.Add(Ui.Text($"{HotkeyService.Gesture("panel")}   quick panel next to the cursor", 13));
                body.Children.Add(Ui.Text($"{HotkeyService.Gesture("history")}   this window", 13));
                body.Children.Add(Ui.Text("Ctrl+K   all commands", 13));
                Toggle("Also open the quick panel with Win+V", App.Settings.WinV, v => { App.Settings.WinV = v; App.Current.ApplyWinV(); });
            }
            else if (step == 1)
            {
                Heading("Pick a look", "Accent colors and more are in Settings.");
                var themes = new WrapPanel();
                foreach (var theme in ThemeService.Themes)
                    themes.Children.Add(Ui.Button("\uE790", theme.Name, () => { App.Settings.Theme = theme.Id; App.Settings.Save(); ThemeService.Apply(); }));
                themes.Children.Add(Ui.Button("\uE7F4", "Follow system", () => { App.Settings.Theme = "system"; App.Settings.Save(); ThemeService.Apply(); }));
                body.Children.Add(themes);
            }
            else
            {
                Heading("Yours and private", "History stays on this computer. You can pause capture at any moment from the title bar or the tray.");
                Toggle("Never save passwords, tokens, one-time codes or card numbers", App.Settings.SkipSensitive, v => App.Settings.SkipSensitive = v);
                Toggle("Start with Windows", App.Settings.StartWithWindows, v => { App.Settings.StartWithWindows = v; StartupService.Set(v); });
            }
            dots.Text = string.Join("  ", Enumerable.Range(0, 3).Select(n => n == step ? "●" : "○"));
            if (step > 0) buttons.Children.Add(Ui.Button("\uE72B", "Back", () => { step--; Draw(); }, style: "Ghost"));
            else buttons.Children.Add(Ui.Button("\uE711", "Skip", Finish, style: "Ghost"));
            var next = Ui.Button(step < 2 ? "\uE72A" : "\uE73E", step < 2 ? "Next" : "Start using ClipFlow", () =>
            {
                if (step == 2) { Finish(); return; }
                step++;
                Draw();
            }, accent: true);
            buttons.Children.Add(next);
            Motion.Enter(body, 10);
            Dispatcher.BeginInvoke(() => next.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        }

        var layout = new StackPanel { Margin = new Thickness(10) };
        layout.Children.Add(body);
        var footer = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
        footer.Docked(buttons, Dock.Right);
        footer.Children.Add(dots);
        layout.Children.Add(footer);
        var card = OverlayCard(layout, 480);
        card.VerticalAlignment = VerticalAlignment.Center;
        Draw();
        ShowOverlay(card, e =>
        {
            if (e.Key != Key.Escape) return;
            Finish();
            e.Handled = true;
        }, () => { });
    }
}
