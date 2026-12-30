using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Controls;
using ClipFlow.Core;
using Microsoft.Win32;

namespace ClipFlow.Views;

/// <summary>Data tab: backup, restore and wipe.</summary>
public sealed partial class SettingsWindow
{
    private const string BackupFilter = "ClipFlow backup (*.clipflow)|*.clipflow";

    private void DataTab(StackPanel panel)
    {
        panel.Children.Add(Ui.Text("Backup and restore", bold: true));
        panel.Children.Add(Ui.Text("History, images, collections, categories and templates are saved to one file. Restoring skips duplicates and deletes nothing.", 12, "Muted"));
        var buttons = new WrapPanel();
        buttons.Children.Add(Ui.Button("\uEDE1", "Export", Export));
        buttons.Children.Add(Ui.Button("\uE896", "Restore from file", Import));
        panel.Children.Add(buttons);

        var heading = Ui.Text("Complete wipe", brush: "Danger", bold: true);
        heading.Margin = new System.Windows.Thickness(0, 24, 0, 0);
        panel.Children.Add(heading);
        panel.Children.Add(Ui.Text("All history, images, collections, categories, templates and statistics are deleted. This cannot be undone. Settings and backups you exported are kept.", 12, "Muted"));
        var wipe = Ui.Button("\uE74D", "Wipe all data", Wipe);
        wipe.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        wipe.SetResourceReference(ForegroundProperty, "Danger");
        panel.Children.Add(wipe);
    }

    private void Wipe()
    {
        if (!Dialogs.Confirm("Delete all ClipFlow data forever? The app will restart.", this)) return;
        try
        {
            App.Db.Wipe();
            App.ClearLog();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            App.Log(ex);
            Dialogs.Info("The wipe did not finish. Close other programs using the data folder and try again.", this);
            return;
        }
        Close();
        App.Current.Restart();
    }

    private void Export()
    {
        var dialog = new SaveFileDialog { Filter = BackupFilter, FileName = $"ClipFlow-{DateTime.Now:yyyy-MM-dd}" };
        if (dialog.ShowDialog(this) != true) return;
        var password = Dialogs.Input("Backup password (empty = no password)", owner: this, secret: true);
        if (password == null) return;
        try
        {
            App.Db.Export(dialog.FileName, password);
            Dialogs.Info(password.Length > 0 ? "Encrypted backup created." : "Backup created. It has no password, so keep it somewhere safe.", this);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or OutOfMemoryException)
        {
            App.Log(ex);
            Dialogs.Info("Could not create the backup. Check the location and free space.", this);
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
                var typed = Dialogs.Input("Backup password", owner: this, secret: true);
                if (typed == null) return;
                password = typed;
            }
            var added = App.Db.Import(dialog.FileName, password);
            Dialogs.Info($"{added} items restored.", this);
        }
        catch (CryptographicException ex)
        {
            App.Log(ex);
            Dialogs.Info("Wrong password or damaged file.", this);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or Microsoft.Data.Sqlite.SqliteException)
        {
            App.Log(ex);
            Dialogs.Info("This backup could not be read. Your current data is unchanged.", this);
        }
    }
}
