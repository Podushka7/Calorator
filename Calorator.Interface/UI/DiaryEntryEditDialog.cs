using System.Globalization;
using Calorator.Interface.Models;

namespace Calorator.Interface.UI;

internal sealed class DiaryEntryEditDialog : Form
{
    private readonly ComboBox _product;
    private readonly TextBox _grams;
    private readonly ComboBox _meal;
    private readonly MealType[] _mealTypes = Enum.GetValues<MealType>();

    public ProductInfo? ReplacementProduct => (_product.SelectedItem as ProductOption)?.Product;
    public double Grams { get; private set; }
    public MealType Meal => _mealTypes[_meal.SelectedIndex];

    public DiaryEntryEditDialog(DiaryEntry entry, IReadOnlyList<ProductInfo> catalog)
    {
        UiTheme.BeginDpiLayout(this);
        Text = "Изменить запись дневника";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, 268);
        BackColor = UiTheme.Background;
        Font = UiTheme.Regular;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24, 20, 24, 20),
            ColumnCount = 2,
            RowCount = 4
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _product = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            MaxDropDownItems = 12,
            Font = UiTheme.Regular
        };
        PopulateProducts(entry.Product, catalog);
        _product.DropDown += (_, _) =>
        {
            int textWidth = _product.Items.Cast<ProductOption>()
                .Max(option => TextRenderer.MeasureText(option.Label, _product.Font).Width);
            int width = textWidth + SystemInformation.VerticalScrollBarWidth + _product.LogicalToDeviceUnits(12);
            _product.DropDownWidth = Math.Min(Screen.FromControl(this).WorkingArea.Width,
                Math.Max(_product.Width, width));
        };
        AddField(layout, 0, "Название продукта", _product);

        _grams = UiTheme.Input(0, 0, 0);
        _grams.Text = entry.Grams.ToString(CultureInfo.CurrentCulture);
        AddField(layout, 1, "Масса порции, г", _grams);

        _meal = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = UiTheme.Regular
        };
        _meal.Items.AddRange(_mealTypes.Select(type => type.ToRussian()).ToArray());
        _meal.SelectedIndex = Array.IndexOf(_mealTypes, entry.MealType);
        AddField(layout, 2, "Приём пищи", _meal);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = Padding.Empty,
            TabIndex = 3
        };
        var save = UiTheme.Button("Сохранить", 0, 0, 140);
        save.Margin = Padding.Empty;
        save.Click += (_, _) => Save();
        actions.Controls.Add(save);
        var cancel = UiTheme.Button("Отмена", 0, 0, 125, primary: false);
        cancel.Margin = new Padding(0, 0, 12, 0);
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(cancel);
        layout.Controls.Add(actions, 0, 3);
        layout.SetColumnSpan(actions, 2);

        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
        ResumeLayout(true);
    }

    private void PopulateProducts(ProductInfo current, IReadOnlyList<ProductInfo> catalog)
    {
        var alternatives = catalog.Where(product => !MatchesSnapshot(product, current)).ToArray();
        var nameCounts = alternatives.Append(current)
            .GroupBy(product => product.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.CurrentCultureIgnoreCase);
        string currentLabel = nameCounts[current.Name] == 1 ? current.Name : $"{current.Name} (в записи)";
        var labels = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase) { currentLabel };
        _product.Items.Add(new ProductOption(currentLabel, null));

        foreach (var product in alternatives)
        {
            string label = product.Name;
            if (nameCounts[product.Name] > 1)
            {
                string details = string.IsNullOrWhiteSpace(product.Barcode)
                    ? $"{product.CaloriesPer100g:0.##} ккал / 100 г"
                    : product.Barcode;
                label = $"{product.Name} ({details})";
            }

            string uniqueLabel = label;
            for (int number = 2; !labels.Add(uniqueLabel); number++)
                uniqueLabel = $"{label} · вариант {number}";
            _product.Items.Add(new ProductOption(uniqueLabel, product));
        }

        _product.SelectedIndex = 0;
    }

    private static bool MatchesSnapshot(ProductInfo product, ProductInfo current) =>
        product.Name == current.Name && product.Barcode == current.Barcode &&
        product.CaloriesPer100g == current.CaloriesPer100g &&
        product.ProteinPer100g == current.ProteinPer100g &&
        product.FatPer100g == current.FatPer100g &&
        product.CarbohydratesPer100g == current.CarbohydratesPer100g;

    private static void AddField(TableLayoutPanel layout, int row, string caption, Control input)
    {
        var label = UiTheme.FitLabel(caption, 0, 0, bold: true);
        label.Anchor = AnchorStyles.Left;
        label.Margin = new Padding(0, 0, 16, 12);
        layout.Controls.Add(label, 0, row);
        input.AccessibleName = caption;
        input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        input.Margin = new Padding(0, 0, 0, 12);
        input.TabIndex = row;
        layout.Controls.Add(input, 1, row);
    }

    private void Save()
    {
        if (!(double.TryParse(_grams.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double grams) ||
              double.TryParse(_grams.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out grams)) ||
            !double.IsFinite(grams) || grams <= 0)
        {
            MessageBox.Show(this, "Укажите массу порции больше нуля.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _grams.Focus();
            return;
        }

        if (_meal.SelectedIndex < 0)
        {
            MessageBox.Show(this, "Выберите приём пищи.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _meal.Focus();
            return;
        }

        Grams = grams;
        DialogResult = DialogResult.OK;
    }

    private sealed record ProductOption(string Label, ProductInfo? Product)
    {
        public override string ToString() => Label;
    }
}
