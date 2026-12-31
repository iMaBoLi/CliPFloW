using System.Windows;
using ClipFlow.Core;
using ClipFlow.Services;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using DataFormats = System.Windows.DataFormats;

namespace ClipFlow.Views;

/// <summary>Text and files dropped on the window are added to the history.</summary>
public sealed partial class MainWindow
{
    private void EnableDrop()
    {
        AllowDrop = true;
        DragOver += (_, e) =>
        {
            e.Effects = Dropped(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            if (Dropped(e) is { } content) SaveToHistory(content.Text, content.Kind);
            e.Handled = true;
        };
    }

    /// <summary>Null for our own rows being dragged out, and for formats the history does not take.</summary>
    private static (string Text, ClipKind Kind)? Dropped(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(ClipboardMonitor.SelfFormat)) return null;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files) return (string.Join("\n", files), ClipKind.File);
        if (e.Data.GetData(DataFormats.UnicodeText) is string text && !string.IsNullOrWhiteSpace(text)) return (text, Classifier.Classify(text));
        return null;
    }

    /// <summary>Adds something the user asked to keep; the capture filters do not apply.</summary>
    internal void SaveToHistory(string text, ClipKind kind)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var item = new ClipItem { Text = text, Kind = kind, SourceApp = "ClipFlow", Size = bytes.Length };
        item.Hash = (int)kind + ":" + Compat.Hex(Compat.Sha256(bytes));
        App.Db.Add(item);
        Notify("Saved to history");
    }
}
