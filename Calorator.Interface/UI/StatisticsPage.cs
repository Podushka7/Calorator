using Calorator.Interface.Models;
using Calorator.Interface.Services;

namespace Calorator.Interface.UI;

public sealed class StatisticsPage : UserControl
{
    private readonly InterfaceController _controller;
    private readonly DateTimePicker _date;
    private readonly Label[] _metrics = new Label[4];
    private readonly Label _footnote;
    private readonly Label _count;

    public StatisticsPage(InterfaceController controller)
    {
        _controller = controller;
        Dock = DockStyle.Fill;
        BackColor = UiTheme.Background;
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(28, 24, 28, 24),
            ColumnCount = 1,
            RowCount = 4,
            BackColor = UiTheme.Background
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        Controls.Add(layout);

        var heading = UiTheme.PageHeading("Статистика питания", "Сводка по записям дневника за выбранную дату");
        layout.Controls.Add(heading, 0, 0);

        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoScroll = true, Padding = new Padding(0, 8, 0, 8) };
        var label = UiTheme.FitLabel("Дата", 0, 0, bold: true);
        label.Margin = new Padding(0, 10, 8, 0);
        tools.Controls.Add(label);
        _date = UiTheme.DatePicker(0, 0, 146);
        _date.Margin = new Padding(0, 2, 18, 0);
        _date.ValueChanged += async (_, _) => await ShowDailySummary();
        tools.Controls.Add(_date);
        var refresh = UiTheme.Button("Обновить", 0, 0, 145);
        refresh.Click += async (_, _) => await ShowDailySummary();
        tools.Controls.Add(refresh);
        layout.Controls.Add(tools, 0, 1);

        var cards = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2,
            Margin = Padding.Empty, Padding = Padding.Empty
        };
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        cards.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        cards.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.Controls.Add(cards, 0, 2);

        string[] titles = ["Калорийность", "Белки", "Жиры", "Углеводы"];
        string[] units = ["ккал", "г", "г", "г"];
        for (int i = 0; i < 4; i++)
        {
            var card = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                ColumnCount = 1, RowCount = 2,
                Padding = new Padding(16, 10, 16, 10),
                Margin = new Padding(i % 2 == 0 ? 0 : 8, 0, i % 2 == 0 ? 8 : 0, 16)
            };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var caption = UiTheme.FitLabel(titles[i], 0, 0, 11, true, UiTheme.Muted);
            caption.Margin = Padding.Empty;
            card.Controls.Add(caption, 0, 0);
            var value = UiTheme.Label($"— {units[i]}", 0, 0, 0, 0, 24, true);
            value.Dock = DockStyle.Fill;
            value.Margin = Padding.Empty;
            value.TextAlign = ContentAlignment.MiddleLeft;
            card.Controls.Add(value, 0, 1);
            _metrics[i] = value;
            cards.Controls.Add(card, i % 2, i / 2);
        }

        var footer = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        _count = UiTheme.Label("", 2, 9, 850, 32, 11, true);
        _count.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        footer.Controls.Add(_count);
        _footnote = UiTheme.Label("", 2, 45, 850, 50, 10, false, UiTheme.Muted);
        _footnote.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _footnote.AutoEllipsis = false;
        footer.Controls.Add(_footnote);
        layout.Controls.Add(footer, 0, 3);
    }

    public Task RefreshAsync() => ShowDailySummary();

    public async Task ShowDailySummary()
    {
        try
        {
            NutritionSummary summary = await _controller.GetStatistics(_date.Value);
            _metrics[0].Text = $"{summary.TotalCalories:F1} ккал";
            _metrics[1].Text = $"{summary.TotalProtein:F1} г";
            _metrics[2].Text = $"{summary.TotalFat:F1} г";
            _metrics[3].Text = $"{summary.TotalCarbohydrates:F1} г";
            _count.Text = $"Записей о продуктах: {summary.EntriesCount}";
            await ShowGoalProgress();
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    public Task ShowNutrition() => ShowDailySummary();

    public async Task ShowGoalProgress()
    {
        var settings = await _controller.LoadSettings();
        NutritionSummary summary = await _controller.GetStatistics(_date.Value);
        IReadOnlyList<WaterRecord> water = await _controller.GetWater(_date.Value);
        double liters = water.Sum(record => (long)record.Milliliters) / 1000.0;
        _footnote.Text = settings.DailyCalorieGoal is double goal
            ? $"Цель: {goal:F0} ккал; записано: {summary.TotalCalories:F1} ккал; " +
              (summary.TotalCalories <= goal
                  ? $"осталось: {goal - summary.TotalCalories:F1} ккал."
                  : $"превышение: {summary.TotalCalories - goal:F1} ккал.") +
              $" Вода: {liters:F3} л."
            : $"Цель по калориям не задана. Выпито воды: {liters:F3} л.";
    }
}
