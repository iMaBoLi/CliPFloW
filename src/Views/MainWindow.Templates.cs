using ClipFlow.Core;

namespace ClipFlow.Views;

public partial class MainWindow
{
    private void InitTemplates()
    {
        AddHeaderButton("\uE70B", "Templates", () => new TemplatesWindow().Show());
        _actions.Add(new ItemAction("Create template from this text", "\uE70B", items =>
        {
            var title = Dialogs.Input("Template title", owner: this)?.Trim();
            if (!string.IsNullOrEmpty(title)) App.Db.SaveTemplate(new ClipTemplate(0, title, items[0].Text));
        }, items => items.Count == 1 && items[0].Kind is not (ClipKind.Image or ClipKind.File)));
    }
}
