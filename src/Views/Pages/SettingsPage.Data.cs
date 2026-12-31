using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using ClipFlow.Core;
using Microsoft.Win32;

namespace ClipFlow.Views.Pages;

/// <summary>Backup, restore and wipe.</summary>
internal sealed partial class SettingsPage
{
    private const string BackupFilter = "ClipFlow backup (*.clipflow)|*.clipflow";

    private void Data()
    {
        Section("Backup and restore");
        Add(Advice("History, images, collections, categories and snippets are saved to one file. Restoring skips duplicates and deletes nothing."), "backup restore export import");
        var buttons = new WrapPanel();
        buttons.Children.Add(Ui.Button("\uEDE1", "Export", Export));
        buttons.Children.Add(Ui.Button("\uE896", "Restore from file", Import));
        Add(buttons, "backup restore export import");

        Section("Complete wipe");
        Add(Advice("All history, images, collections, categories, snippets and statistics are deleted. This cannot be undone. Settings and backups you exported are kept."), "wipe delete all reset");
        var wipe = Ui.Button("\uE74D", "Wipe all data", Wipe);
        wipe.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        wipe.SetResourceReference(Control.ForegroundProperty, "Danger");
        Add(wipe, "wipe delete all reset");
    }

    private void Wipe()
    {
        if (!Dialogs.Confirm("Delete all ClipFlow data forever? The app will restart.", Shell)) return;
        try
        {
            Shell.Forget();
            App.Db.Wipe();
            App.ClearLog();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            App.Log(ex);
            Dialogs.Info("The wipe did not finish. Close other programs using the data folder and try again.", Shell);
            return;
        }
        App.Current.Restart();
    }

    private void Export()
    {
        var dialog = new SaveFileDialog { Filter = BackupFilter, FileName = $"ClipFlow-{DateTime.Now:yyyy-MM-dd}" };
        if (dialog.ShowDialog(Shell) != true) return;
        var password = Dialogs.Input("Backup password (empty = no password)", owner: Shell, secret: true);
        if (password == null) return;
        try
        {
            Ui.Busy(() => App.Db.Export(dialog.FileName, password));
            Dialogs.Info(password.Length > 0 ? "Encrypted backup created." : "Backup created. It has no password, so keep it somewhere safe.", Shell);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or OutOfMemoryException)
        {
            App.Log(ex);
            Dialogs.Info("Could not create the backup. Check the location and free space.", Shell);
        }
    }

    private void Import()
    {
        var dialog = new OpenFileDialog { Filter = BackupFilter };
        if (dialog.ShowDialog(Shell) != true) return;
        try
        {
            var password = "";
            if (Database.IsSealed(dialog.FileName))
            {
                var typed = Dialogs.Input("Backup password", owner: Shell, secret: true);
                if (typed == null) return;
                password = typed;
            }
            var added = Ui.Busy(() => App.Db.Import(dialog.FileName, password));
            Dialogs.Info($"{added} items restored.", Shell);
        }
        catch (CryptographicException ex)
        {
            App.Log(ex);
            Dialogs.Info("Wrong password or damaged file.", Shell);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or Microsoft.Data.Sqlite.SqliteException)
        {
            App.Log(ex);
            Dialogs.Info("This backup could not be read. Your current data is unchanged.", Shell);
        }
    }
}
