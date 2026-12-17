using Calorator.Interface.Models;
using Calorator.Interface.Services;

namespace Calorator.Interface.UI;

public sealed class DiaryPage : UserControl
{
    private readonly InterfaceController _controller;
    private readonly DateTimePicker _date;
    private readonly DataGridView _grid;
    private readonly Label _total;
    private readonly Label _empty;
    private bool _editingEntry;

    public DiaryPage(InterfaceController controller)
    {
        _controller = controller;
        BackColor = UiTheme.Background;
        Dock = DockStyle.Fill;

        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(28, 24, 28, 24),
            Margin = Padding.Empty,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UiTheme.Background
        };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(page);

        page.Controls.Add(UiTheme.PageHeading("Дневник питания",
            "Записи о продуктах и приёмах пищи за выбранный день"), 0, 0);

        var tools = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 8, 0, 8),
            Margin = Padding.Empty
        };
        page.Controls.Add(tools, 0, 1);
        var dateLabel = UiTheme.FitLabel("Дата", 0, 0, bold: true);
        dateLabel.Margin = new Padding(0, 10, 8, 0);
        tools.Controls.Add(dateLabel);

        _date = UiTheme.DatePicker(0, 0, 146);
        _date.Margin = new Padding(0, 2, 18, 6);
        _date.ValueChanged += async (_, _) => await LoadEntries(_date.Value);
        tools.Controls.Add(_date);

        var add = UiTheme.Button("+ Добавить продукт", 0, 0, 205);
        add.Margin = new Padding(0, 0, 12, 6);
        add.Click += async (_, _) => await AddProduct();
        tools.Controls.Add(add);

        var edit = UiTheme.Button("Изменить запись", 0, 0, 175, primary: false);
        edit.Margin = new Padding(0, 0, 12, 6);
        edit.Enabled = false;
        edit.Click += async (_, _) => await EditEntry();
        tools.Controls.Add(edit);

        var remove = UiTheme.Button("Удалить запись", 0, 0, 175, primary: false);
        remove.Margin = new Padding(0, 0, 0, 6);
        remove.Click += async (_, _) => await RemoveEntry();
        tools.Controls.Add(remove);

        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(16),
            Margin = Padding.Empty,
            ColumnCount = 1,
            RowCount = 2
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        page.Controls.Add(card, 0, 2);

        var gridHost = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Color.White };
        card.Controls.Add(gridHost, 0, 0);
        _grid = UiTheme.Grid(0, 0, 0, 0);
        _grid.Dock = DockStyle.Fill;
        UiTheme.AddGridColumn(_grid, "meal", "Приём пищи", typeof(string));
        UiTheme.AddGridColumn(_grid, "name", "Продукт", typeof(string));
        UiTheme.AddGridColumn(_grid, "grams", "Порция, г", typeof(double));
        UiTheme.AddGridColumn(_grid, "calories", "Ккал", typeof(double), "F1");
        UiTheme.AddGridColumn(_grid, "protein", "Белки, г", typeof(double), "F1");
        UiTheme.AddGridColumn(_grid, "fat", "Жиры, г", typeof(double), "F1");
        UiTheme.AddGridColumn(_grid, "carbs", "Углеводы, г", typeof(double), "F1");
        _grid.Columns["name"]!.FillWeight = 160;
        _grid.Columns["name"]!.MinimumWidth = 150;
        _grid.Columns["meal"]!.MinimumWidth = 105;
        foreach (var key in new[] { "grams", "calories", "protein", "fat", "carbs" })
            _grid.Columns[key]!.MinimumWidth = 85;
        _grid.SelectionChanged += (_, _) => edit.Enabled = _grid.SelectedRows.Count > 0;
        gridHost.Controls.Add(_grid);

        _empty = UiTheme.FitLabel("Записей пока нет — добавьте первый продукт.", 0, 0, 11, color: UiTheme.Muted);
        _empty.BackColor = Color.White;
        _empty.TextAlign = ContentAlignment.MiddleCenter;
        _empty.Visible = false;
        gridHost.Controls.Add(_empty);
        gridHost.Resize += (_, _) =>
        {
            _empty.MaximumSize = new Size(Math.Max(1, gridHost.ClientSize.Width - 20), 0);
            _empty.Left = (gridHost.ClientSize.Width - _empty.Width) / 2;
            _empty.Top = Math.Max(_grid.ColumnHeadersHeight, (gridHost.ClientSize.Height - _empty.Height) / 2);
            if (_empty.Visible) _empty.BringToFront();
        };

        _total = UiTheme.Label("", 0, 0, 700, 35, 10, true);
        _total.Dock = DockStyle.Fill;
        _total.Margin = new Padding(2, 12, 2, 0);
        _total.TextAlign = ContentAlignment.MiddleLeft;
        card.Controls.Add(_total, 0, 1);
    }

    public Task RefreshAsync() => LoadEntries(_date.Value);

    public Task LoadEntries(DateTime date) => LoadEntries(date, null);

    private async Task LoadEntries(DateTime date, int? selectedEntryId)
    {
        try
        {
            var entries = await _controller.GetDiaryEntries(date);
            _grid.Rows.Clear();
            foreach (var entry in entries)
            {
                int row = _grid.Rows.Add(entry.MealType.ToRussian(), entry.Product.Name, entry.Grams,
                    entry.Calories, entry.Protein, entry.Fat, entry.Carbohydrates);
                _grid.Rows[row].Tag = entry;
            }
            UiTheme.RestoreGridSort(_grid);
            _empty.Visible = entries.Count == 0;
            if (_empty.Visible) _empty.BringToFront();
            _total.Text = $"Итого за день: {entries.Sum(x => x.Calories):F1} ккал  ·  Б: {entries.Sum(x => x.Protein):F1} г  ·  Ж: {entries.Sum(x => x.Fat):F1} г  ·  У: {entries.Sum(x => x.Carbohydrates):F1} г";
            _grid.ClearSelection();
            if (selectedEntryId is int id && _grid.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(row => row.Tag is DiaryEntry entry && entry.Id == id) is { } selectedRow)
            {
                _grid.CurrentCell = selectedRow.Cells["name"];
                selectedRow.Selected = true;
            }
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    public async Task AddProduct()
    {
        using var dialog = new ProductPickerDialog(_controller);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.SelectedProduct is null) return;
        try
        {
            await _controller.AddToDiary(dialog.SelectedProduct, dialog.SelectedGrams, dialog.SelectedMealType, _date.Value);
            await LoadEntries(_date.Value);
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    private async Task EditEntry()
    {
        if (_editingEntry) return;
        if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not DiaryEntry item)
        {
            MessageBox.Show(FindForm(), "Сначала выберите запись в таблице.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _editingEntry = true;
        try
        {
            var catalog = await _controller.GetCatalogProducts();
            if (IsDisposed || !Visible) return;
            using var dialog = new DiaryEntryEditDialog(item, catalog);
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

            bool updated = await _controller.UpdateDiaryEntry(item.Id, dialog.ReplacementProduct, dialog.Grams, dialog.Meal);
            await LoadEntries(_date.Value, updated ? item.Id : null);
            if (!updated)
            {
                MessageBox.Show(FindForm(), "Запись больше недоступна.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
        finally { _editingEntry = false; }
    }

    public async Task RemoveEntry()
    {
        if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not DiaryEntry item)
        {
            MessageBox.Show(FindForm(), "Сначала выберите запись в таблице.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(FindForm(), $"Удалить запись «{item.Product.Name}»?", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            await _controller.RemoveEntry(item.Id);
            await LoadEntries(_date.Value);
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }
}
