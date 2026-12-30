using ClipFlow.Core;

namespace ClipFlow.Services;

/// <summary>Multi Paste: items pasted one by one, in the order chosen.</summary>
public static class PasteQueue
{
    private static readonly Queue<ClipItem> Pending = new();
    private static bool _busy;

    public static int Count => Pending.Count;

    public static void Load(IEnumerable<ClipItem> items)
    {
        Pending.Clear();
        foreach (var item in items) Pending.Enqueue(item);
    }

    public static async Task PasteNextAsync(IntPtr target)
    {
        if (_busy || Pending.Count == 0) return;
        _busy = true;
        try { await PasteService.PasteAsync(Pending.Dequeue(), target); }
        finally { _busy = false; }
    }

    public static async Task PasteAllAsync(IntPtr target)
    {
        while (Pending.Count > 0)
        {
            await PasteNextAsync(target);
            await Task.Delay(300); // give the target time to read the clipboard
        }
    }
}
