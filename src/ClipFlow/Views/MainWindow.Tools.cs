using ClipFlow.Core;

namespace ClipFlow.Views;

public partial class MainWindow
{
    private void InitTools()
    {
        static bool Textual(List<ClipItem> items) => items.All(i => i.Kind is not (ClipKind.Image or ClipKind.File));
        _actions.Add(new ItemAction("Text tools", "\uE90F",
            items => new TextToolsWindow(string.Join(Environment.NewLine, items.Select(i => i.Text))).Show(), Textual));
        AddHeaderButton("\uE90F", "Text tools", () => new TextToolsWindow("").Show());
    }
}
