namespace ClipFlow.Views;

public partial class MainWindow
{
    private void InitStats() => AddHeaderButton("\uE9D2", "آمار استفاده", () => new StatsWindow().Show());
}
