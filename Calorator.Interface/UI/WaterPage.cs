using Calorator.Interface.Models;
using Calorator.Interface.Services;

namespace Calorator.Interface.UI;

public sealed class WaterPage : UserControl
{
    private readonly InterfaceController _controller;
    private readonly DateTimePicker _date;
    private readonly NumericUpDown _milliliters;
    private readonly DataGridView _grid;
    private readonly Label _total;

    public WaterPage(InterfaceController controller)
    {
        _controller = controller;
        Dock = DockStyle.Fill;
        BackColor = UiTheme.Background;
        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(28, 24, 28, 24),
            ColumnCount = 1, RowCount = 3, BackColor = UiTheme.Background
        };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(page);

        page.Controls.Add(UiTheme.PageHeading("Вода",
            "Записывайте выпитую воду. Итог за день показан в литрах."), 0, 0);

        var tools = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true, Padding = new Padding(0, 8, 0, 8), Margin = Padding.Empty
        };
        page.Controls.Add(tools, 0, 1);
        var dateLabel = UiTheme.FitLabel("Дата", 0, 0, bold: true);
        dateLabel.Margin = new Padding(0, 10, 8, 0);
        tools.Controls.Add(dateLabel);
        _date = UiTheme.DatePicker(0, 0, 146);
        _date.Margin = new Padding(0, 2, 20, 0);
        _date.ValueChanged += async (_, _) => await RefreshAsync();
        tools.Controls.Add(_date);
        var amountLabel = UiTheme.FitLabel("Объём, мл", 0, 0, 10, true);
        amountLabel.Margin = new Padding(0, 10, 8, 0);
        tools.Controls.Add(amountLabel);
        _milliliters = new NumericUpDown
        {
            Width = 110, Height = 34, Minimum = 1, Maximum = 10000,
            Value = 250, Font = UiTheme.Regular, Margin = new Padding(0, 3, 18, 0)
        };
        tools.Controls.Add(_milliliters);
        var add = UiTheme.Button("+ Добавить", 0, 0, 145);
        add.AutoSize = true;
        add.Margin = new Padding(0, 0, 12, 4);
        add.Click += async (_, _) => await AddAsync();
        tools.Controls.Add(add);
        var edit = UiTheme.Button("Изменить объём", 0, 0, 160, primary: false);
        edit.AutoSize = true;
        edit.Margin = new Padding(0, 0, 12, 4);
        edit.Enabled = false;
        edit.Click += async (_, _) => await EditAsync();
        tools.Controls.Add(edit);
        var remove = UiTheme.Button("Удалить запись", 0, 0, 180, primary: false);
        remove.AutoSize = true;
        remove.Margin = new Padding(0, 0, 0, 4);
        remove.Click += async (_, _) => await RemoveAsync();
        tools.Controls.Add(remove);

        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(16),
            ColumnCount = 1, RowCount = 2
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        page.Controls.Add(card, 0, 2);
        _grid = UiTheme.Grid(0, 0, 0, 0);
        _grid.Dock = DockStyle.Fill;
        UiTheme.AddGridColumn(_grid, "time", "Время", typeof(TimeOnly), "HH:mm");
        UiTheme.AddGridColumn(_grid, "milliliters", "Объём, мл", typeof(int));
        _grid.SelectionChanged += (_, _) => edit.Enabled = _grid.SelectedRows.Count > 0;
        card.Controls.Add(_grid, 0, 0);
        _total = UiTheme.Label("", 0, 0, 600, 35, 10, true);
        _total.Dock = DockStyle.Fill;
        _total.Margin = new Padding(2, 12, 2, 0);
        card.Controls.Add(_total, 0, 1);
    }

    public Task RefreshAsync() => RefreshAsync(null);

    private async Task RefreshAsync(int? selectedEntryId)
    {
        try
        {
            IReadOnlyList<WaterRecord> records = await _controller.GetWater(_date.Value);
            _grid.Rows.Clear();
            DataGridViewRow? selectedRow = null;
            foreach (WaterRecord record in records)
            {
                int row = _grid.Rows.Add(record.Time, record.Milliliters);
                _grid.Rows[row].Tag = record;
                if (record.Id == selectedEntryId)
                    selectedRow = _grid.Rows[row];
            }
            UiTheme.RestoreGridSort(_grid);
            _grid.ClearSelection();
            if (selectedRow is not null)
            {
                _grid.CurrentCell = selectedRow.Cells["milliliters"];
                selectedRow.Selected = true;
            }
            _total.Text = $"Итого за день: {records.Sum(record => (long)record.Milliliters) / 1000.0:F3} л";
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    private async Task AddAsync()
    {
        try
        {
            await _controller.AddWater(_date.Value, (int)_milliliters.Value);
            await RefreshAsync();
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    private async Task EditAsync()
    {
        if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not WaterRecord selected)
            return;

        using var dialog = new WaterAmountDialog(selected, (int)_milliliters.Minimum, (int)_milliliters.Maximum);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;

        try
        {
            bool updated = await _controller.UpdateWater(selected.Id, dialog.Milliliters);
            await RefreshAsync(updated ? selected.Id : null);
            if (!updated)
                MessageBox.Show(FindForm(), "Запись уже удалена или недоступна.", "Calorator",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    private async Task RemoveAsync()
    {
        if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not WaterRecord selected)
        {
            MessageBox.Show(FindForm(), "Сначала выберите запись в таблице.", "Calorator",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            await _controller.RemoveWater(selected.Id);
            await RefreshAsync();
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }
}
