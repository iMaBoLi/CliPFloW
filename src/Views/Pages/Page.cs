using System.Windows;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClipFlow.Views.Pages;

/// <summary>One workspace inside the main window.</summary>
internal abstract class Page
{
    protected Page(MainWindow shell) => Shell = shell;

    protected MainWindow Shell { get; }
    public abstract FrameworkElement View { get; }

    /// <summary>Called each time the page is opened.</summary>
    public virtual void Shown() { }

    /// <summary>True when the page used the key.</summary>
    public virtual bool Key(KeyEventArgs e) => false;

    public virtual void Closed() { }
}
