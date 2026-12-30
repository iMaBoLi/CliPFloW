using ClipFlow.Core;

namespace ClipFlow.Views;

public partial class MainWindow
{
    private void InitQuickSlots()
    {
        _actions.Add(new ItemAction("Quick paste shortcut", "\uE945", items =>
        {
            var menu = Menu();
            void Assign(int slot)
            {
                var changed = App.Db.Items.Where(i => slot > 0 && i.QuickSlot == slot).ToList();
                changed.ForEach(i => i.QuickSlot = 0);
                items[0].QuickSlot = slot;
                // A slotted item is pinned so history limits never remove it.
                if (slot > 0) items[0].Pinned = true;
                changed.Add(items[0]);
                App.Db.Save(changed);
            }
            for (var n = 1; n <= 9; n++)
            {
                var slot = n;
                Entry(menu, items[0].QuickSlot == slot ? "\uE73E" : "\uE945", Services.HotkeyService.Gesture("quick" + slot), () => Assign(slot));
            }
            Entry(menu, "\uE711", "No shortcut", () => Assign(0));
            menu.IsOpen = true;
        }, items => items.Count == 1));
    }
}
