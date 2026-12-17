using Calorator.Interface.Services;

namespace Calorator.Interface.UI;

/// <summary>Main window for the integrated diary, product search, water and account settings.</summary>
public sealed class MainWindow : Form
{
    private readonly InterfaceController _controller;
    private readonly Panel _content;
    private readonly Dictionary<string, Button> _navigation = new();
    private readonly DiaryPage _diary;
    private readonly ProductSearchPage _search;
    private readonly StatisticsPage _statistics;
    private readonly WaterPage _water;
    private readonly SettingsPage _settings;

    public MainWindow(InterfaceController controller)
    {
        UiTheme.BeginDpiLayout(this);
        _controller = controller;
        Text = "Calorator — дневник питания";
        MinimumSize = new Size(780, 530);
        ClientSize = new Size(1280, 750);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UiTheme.Background;
        Font = UiTheme.Regular;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            ColumnCount = 2,
            RowCount = 1,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize,
            BackColor = UiTheme.Background
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 218f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        Controls.Add(layout);

        var sidebar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(14, 26, 14, 0),
            BackColor = UiTheme.Navy, ColumnCount = 1, RowCount = 7, AutoScroll = true
        };
        sidebar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int row = 0; row < 6; row++)
            sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(sidebar, 0, 0);
        var brand = UiTheme.PageHeading("Calorator", "учёт питания");
        brand.Margin = new Padding(8, 0, 0, 28);
        brand.GetControlFromPosition(0, 0)!.ForeColor = Color.White;
        brand.GetControlFromPosition(0, 1)!.ForeColor = Color.FromArgb(160, 182, 200);
        sidebar.Controls.Add(brand, 0, 0);

        AddNav(sidebar, "Дневник питания", 1, "diary", OpenDiary);
        AddNav(sidebar, "Поиск продуктов", 2, "search", OpenSearch);
        AddNav(sidebar, "Вода", 3, "water", OpenWater);
        AddNav(sidebar, "Статистика", 4, "statistics", OpenStatistics);
        AddNav(sidebar, "Настройки", 5, "settings", OpenSettings);

        _content = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = UiTheme.Background
        };
        layout.Controls.Add(_content, 1, 0);

        _diary = new DiaryPage(_controller);
        _search = new ProductSearchPage(_controller, () => { OpenDiary(); return Task.CompletedTask; });
        _statistics = new StatisticsPage(_controller);
        _water = new WaterPage(_controller);
        _settings = new SettingsPage(_controller);
        // All pages must be attached before the form scales its controls.
        foreach (var page in new UserControl[] { _diary, _search, _statistics, _water, _settings })
        {
            page.Visible = false;
            page.Dock = DockStyle.Fill;
            page.Margin = Padding.Empty;
            _content.Controls.Add(page);
        }
        Shown += (_, _) => OpenDiary();
        ResumeLayout(true);
    }

    protected override void OnLoad(EventArgs e)
    {
        UiTheme.FitToWorkingArea(this, Screen.FromControl(this).WorkingArea);
        base.OnLoad(e);
    }

    private void AddNav(TableLayoutPanel parent, string caption, int row, string key, Action go)
    {
        var button = new Button
        {
            Dock = DockStyle.Fill, AutoSize = true, MinimumSize = new Size(0, 44),
            Margin = new Padding(0, 0, 0, 6), Padding = new Padding(8, 0, 8, 0),
            Text = caption,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI Semibold", 10),
            FlatStyle = FlatStyle.Flat,
            BackColor = UiTheme.Navy,
            ForeColor = Color.FromArgb(211, 221, 232),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => go();
        parent.Controls.Add(button, 0, row);
        _navigation[key] = button;
    }

    private void ShowPage(UserControl page, string key, Func<Task> reload)
    {
        _content.SuspendLayout();
        foreach (Control child in _content.Controls) child.Visible = false;
        page.Visible = true;
        page.BringToFront();
        _content.ResumeLayout();
        foreach (var item in _navigation)
        {
            item.Value.BackColor = item.Key == key ? UiTheme.Accent : UiTheme.Navy;
            item.Value.ForeColor = item.Key == key ? Color.White : Color.FromArgb(211, 221, 232);
        }
        _ = SafeReloadAsync(reload);
    }

    private async Task SafeReloadAsync(Func<Task> reload)
    {
        try { await reload(); }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    public void OpenDiary() => ShowPage(_diary, "diary", _diary.RefreshAsync);
    public void OpenSearch() => ShowPage(_search, "search", _search.RefreshAsync);
    public void OpenStatistics() => ShowPage(_statistics, "statistics", _statistics.RefreshAsync);
    public void OpenWater() => ShowPage(_water, "water", _water.RefreshAsync);
    public void OpenSettings() => ShowPage(_settings, "settings", _settings.RefreshAsync);
}
