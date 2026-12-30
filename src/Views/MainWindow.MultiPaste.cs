using ClipFlow.Services;

namespace ClipFlow.Views;

public partial class MainWindow
{
    private void InitMultiPaste()
    {
        _actions.Add(new ItemAction("Multi Paste", "\uE762", items =>
        {
            // Oldest first matches the order things were copied.
            new MultiPasteWindow(items.OrderBy(i => i.CreatedAt).ToList()) { Owner = this }.Show();
        }, items => items.Count > 1));
        _actions.Add(new ItemAction("Paste into previous app", "\uE77F", async items =>
        {
            var target = ForegroundTracker.LastExternal;
            var item = items[0];
            Close();
            await PasteService.PasteAsync(item, target);
        }, items => items.Count == 1));
    }
}
