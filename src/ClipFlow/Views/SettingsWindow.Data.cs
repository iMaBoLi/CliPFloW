using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Controls;
using ClipFlow.Core;
using Microsoft.Win32;

namespace ClipFlow.Views;

/// <summary>Data tab: backup, restore and wipe.</summary>
public sealed partial class SettingsWindow
{
    private const string BackupFilter = "پشتیبان ClipFlow (*.clipflow)|*.clipflow";

    private void DataTab(StackPanel panel)
    {
        panel.Children.Add(Ui.Text("پشتیبان‌گیری و بازیابی", bold: true));
        panel.Children.Add(Ui.Text("تاریخچه، تصاویر، مجموعه‌ها، دسته‌ها و قالب‌ها در یک فایل ذخیره می‌شوند. بازیابی، موارد تکراری را رد می‌کند و چیزی را پاک نمی‌کند.", 12, "Muted"));
        var buttons = new WrapPanel();
        buttons.Children.Add(Ui.Button("\uEDE1", "خروجی گرفتن", Export));
        buttons.Children.Add(Ui.Button("\uE896", "بازیابی از فایل", Import));
        panel.Children.Add(buttons);

        var heading = Ui.Text("پاک‌سازی کامل", brush: "Danger", bold: true);
        heading.Margin = new System.Windows.Thickness(0, 24, 0, 0);
        panel.Children.Add(heading);
        panel.Children.Add(Ui.Text("همه‌ی تاریخچه، تصاویر، مجموعه‌ها، دسته‌ها، قالب‌ها و آمار حذف می‌شوند. برگشت ندارد. تنظیمات و فایل‌هایی که خودتان خروجی گرفته‌اید می‌مانند.", 12, "Muted"));
        var wipe = Ui.Button("\uE74D", "پاک‌سازی همه‌ی داده‌ها", Wipe);
        wipe.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        wipe.SetResourceReference(ForegroundProperty, "Danger");
        panel.Children.Add(wipe);
    }

    private void Wipe()
    {
        if (!Dialogs.Confirm("همه‌ی داده‌های ClipFlow برای همیشه حذف شوند؟ برنامه دوباره اجرا می‌شود.", this)) return;
        try
        {
            App.Db.Wipe();
            App.ClearLog();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            App.Log(ex);
            Dialogs.Info("پاک‌سازی کامل نشد. برنامه‌های دیگری که به پوشه‌ی داده دسترسی دارند را ببندید و دوباره تلاش کنید.", this);
            return;
        }
        Close();
        App.Current.Restart();
    }

    private void Export()
    {
        var dialog = new SaveFileDialog { Filter = BackupFilter, FileName = $"ClipFlow-{DateTime.Now:yyyy-MM-dd}" };
        if (dialog.ShowDialog(this) != true) return;
        var password = Dialogs.Input("رمز فایل پشتیبان (خالی = بدون رمز)", owner: this, secret: true);
        if (password == null) return;
        try
        {
            App.Db.Export(dialog.FileName, password);
            Dialogs.Info(password.Length > 0 ? "پشتیبان رمزدار ساخته شد." : "پشتیبان ساخته شد. این فایل رمز ندارد؛ جای امنی نگهش دارید.", this);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or OutOfMemoryException)
        {
            App.Log(ex);
            Dialogs.Info("ساخت پشتیبان ممکن نشد. محل ذخیره و فضای خالی را بررسی کنید.", this);
        }
    }

    private void Import()
    {
        var dialog = new OpenFileDialog { Filter = BackupFilter };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var password = "";
            if (Database.IsSealed(dialog.FileName))
            {
                var typed = Dialogs.Input("رمز فایل پشتیبان", owner: this, secret: true);
                if (typed == null) return;
                password = typed;
            }
            var added = App.Db.Import(dialog.FileName, password);
            Dialogs.Info($"{added} مورد بازیابی شد.", this);
        }
        catch (CryptographicException ex)
        {
            App.Log(ex);
            Dialogs.Info("رمز اشتباه است یا فایل آسیب دیده است.", this);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or Microsoft.Data.Sqlite.SqliteException)
        {
            App.Log(ex);
            Dialogs.Info("این فایل پشتیبان خوانده نشد؛ داده‌های فعلی تغییری نکردند.", this);
        }
    }
}
