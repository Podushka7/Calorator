using Calorator.Interface.Models;
using Calorator.Interface.Services;

namespace Calorator.Interface.UI;

/// <summary>Selects a product and portion without direct database access.</summary>
public sealed class ProductPickerDialog : Form
{
    private readonly InterfaceController _controller;
    private readonly TextBox _query;
    private readonly DataGridView _grid;
    private readonly NumericUpDown _grams;
    private readonly ComboBox _meal;
    private readonly ProductLookup _lookup;

    public ProductInfo? SelectedProduct { get; private set; }
    public double SelectedGrams => (double)_grams.Value;
    public MealType SelectedMealType => (MealType)_meal.SelectedIndex;

    public ProductPickerDialog(InterfaceController controller)
    {
        UiTheme.BeginDpiLayout(this);
        _controller = controller;
        Text = "Добавить продукт в дневник";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(736, 548);
        BackColor = UiTheme.Background;
        Font = UiTheme.Regular;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24, 20, 24, 20),
            ColumnCount = 1,
            RowCount = 5
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var heading = UiTheme.FitLabel("Выберите продукт", 0, 0, 18, true);
        heading.Margin = new Padding(0, 0, 0, 12);
        layout.Controls.Add(heading, 0, 0);

        var search = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 12),
            ColumnCount = 2,
            RowCount = 1,
            TabIndex = 0
        };
        search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        search.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _query = UiTheme.Input(0, 0, 0, "Название или штрихкод");
        _query.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _query.Margin = new Padding(0, 0, 12, 0);
        _query.TabIndex = 0;
        search.Controls.Add(_query, 0, 0);
        var find = UiTheme.Button("Поиск", 0, 0, 128);
        find.AutoSize = true;
        find.Margin = Padding.Empty;
        find.TabIndex = 1;
        find.Click += async (_, _) => await FindAsync();
        _query.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await FindAsync(); } };
        search.Controls.Add(find, 1, 0);
        layout.Controls.Add(search, 0, 1);

        _grid = UiTheme.Grid(0, 0, 0, 0);
        _grid.Dock = DockStyle.Fill;
        _grid.Margin = new Padding(0, 0, 0, 12);
        _grid.TabIndex = 1;
        UiTheme.AddGridColumn(_grid, "name", "Продукт", typeof(string));
        UiTheme.AddGridColumn(_grid, "cal", "Ккал / 100 г", typeof(double), "F0");
        UiTheme.AddGridColumn(_grid, "protein", "Б, г", typeof(double), "F1");
        UiTheme.AddGridColumn(_grid, "fat", "Ж, г", typeof(double), "F1");
        UiTheme.AddGridColumn(_grid, "carbs", "У, г", typeof(double), "F1");
        _grid.Columns["name"]!.FillWeight = 255;
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) Accept();
        };
        layout.Controls.Add(_grid, 0, 2);

        var portion = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 12),
            ColumnCount = 2,
            RowCount = 2,
            TabIndex = 2
        };
        portion.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        portion.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        portion.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        portion.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var gramsLabel = UiTheme.FitLabel("Масса порции, г", 0, 0, 10, true);
        gramsLabel.Margin = new Padding(0, 0, 12, 4);
        portion.Controls.Add(gramsLabel, 0, 0);
        var mealLabel = UiTheme.FitLabel("Приём пищи", 0, 0, 10, true);
        mealLabel.Margin = new Padding(0, 0, 0, 4);
        portion.Controls.Add(mealLabel, 1, 0);
        _grams = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 12, 0),
            Minimum = 1,
            Maximum = 3000,
            Value = 100,
            Font = UiTheme.Regular,
            TabIndex = 1
        };
        portion.Controls.Add(_grams, 0, 1);
        _meal = new ComboBox
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = UiTheme.Regular,
            TabIndex = 3
        };
        _meal.Items.AddRange(["Завтрак", "Обед", "Ужин", "Перекус"]);
        _meal.SelectedIndex = 0;
        gramsLabel.TabIndex = 0;
        mealLabel.TabIndex = 2;
        portion.Controls.Add(_meal, 1, 1);
        layout.Controls.Add(portion, 0, 3);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            TabIndex = 3
        };
        var accept = UiTheme.Button("Добавить", 0, 0, 152);
        accept.AutoSize = true;
        accept.Margin = Padding.Empty;
        accept.TabIndex = 1;
        accept.Click += (_, _) => Accept();
        actions.Controls.Add(accept);
        var cancel = UiTheme.Button("Отмена", 0, 0, 152, primary: false);
        cancel.AutoSize = true;
        cancel.Margin = new Padding(0, 0, 12, 0);
        cancel.TabIndex = 0;
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(cancel);
        layout.Controls.Add(actions, 0, 4);
        Controls.Add(layout);

        AcceptButton = accept;
        CancelButton = cancel;
        _lookup = new ProductLookup(this);
        _query.TextChanged += async (_, _) => await FindAsync(waitForTyping: true);
        Shown += async (_, _) => await FindAsync();
        FormClosed += (_, _) => _lookup.Cancel();
        Disposed += (_, _) => _lookup.Cancel();
        ResumeLayout(performLayout: true);
    }

    protected override void OnLoad(EventArgs e)
    {
        // DPI scaling can make the requested dialog larger than the owner's screen.
        Rectangle workArea = Screen.FromControl(Owner ?? this).WorkingArea;
        Size = new Size(Math.Min(Width, workArea.Width), Math.Min(Height, workArea.Height));
        base.OnLoad(e);
    }

    private Task FindAsync(bool waitForTyping = false)
    {
        string query = _query.Text;
        _grid.ClearSelection();

        return _lookup.RunAsync(async ct =>
        {
            var results = await _controller.SearchProducts(query, ct);
            ct.ThrowIfCancellationRequested();
            _grid.Rows.Clear();
            foreach (var product in results)
            {
                int row = _grid.Rows.Add(product.Name, product.CaloriesPer100g, product.ProteinPer100g,
                    product.FatPer100g, product.CarbohydratesPer100g);
                _grid.Rows[row].Tag = product;
            }
            UiTheme.RestoreGridSort(_grid);
            _grid.ClearSelection();
        }, waitForTyping);
    }

    private void Accept()
    {
        if (_lookup.IsRunning) return;
        if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not ProductInfo product)
        {
            MessageBox.Show(this, "Выберите продукт из списка.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        SelectedProduct = product;
        DialogResult = DialogResult.OK;
        Close();
    }
}
