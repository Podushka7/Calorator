using System.Globalization;
using Calorator.Interface.Models;

namespace Calorator.Interface.UI;

/// <summary>Manual product entry and completion of missing data returned by 1C.</summary>
public sealed class ManualProductDialog : Form
{
    private readonly TextBox _name;
    private readonly TextBox _barcode;
    private readonly TextBox _calories;
    private readonly TextBox _protein;
    private readonly TextBox _fat;
    private readonly TextBox _carbohydrates;

    public ProductInfo? Product { get; private set; }

    public ManualProductDialog(NutritionApp.BarcodeRecognition.ProductInfo? partial = null)
    {
        UiTheme.BeginDpiLayout(this);
        Text = partial is null ? "Создать продукт" : "Дополнить данные продукта";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(510, 425);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UiTheme.Background;
        Font = UiTheme.Regular;

        Controls.Add(UiTheme.Label(Text, 24, 18, 450, 38, 17, true));
        Controls.Add(UiTheme.Label("Название", 24, 70, 150, 26, 10, true));
        _name = UiTheme.Input(190, 68, 290);
        _name.AccessibleName = "Название";
        _name.Text = partial?.Name ?? string.Empty;
        Controls.Add(_name);
        Controls.Add(UiTheme.Label("Штрихкод (необязательно)", 24, 112, 190, 26, 10, true));
        _barcode = UiTheme.Input(235, 110, 245);
        _barcode.Text = partial?.Barcode ?? string.Empty;
        Controls.Add(_barcode);

        _calories = AddNutritionInput("Ккал / 100 г", 155, partial?.CaloriesPer100g);
        _protein = AddNutritionInput("Белки, г / 100 г", 199, partial?.ProteinPer100g);
        _fat = AddNutritionInput("Жиры, г / 100 г", 243, partial?.FatPer100g);
        _carbohydrates = AddNutritionInput("Углеводы, г / 100 г", 287, partial?.CarbohydratesPer100g);

        var save = UiTheme.Button("Готово", 319, 360, 160);
        save.Click += (_, _) => Accept();
        Controls.Add(save);
        var cancel = UiTheme.Button("Отмена", 145, 360, 160, primary: false);
        cancel.DialogResult = DialogResult.Cancel;
        Controls.Add(cancel);
        AcceptButton = save;
        CancelButton = cancel;
        ResumeLayout(true);
    }

    private TextBox AddNutritionInput(string caption, int top, double? initialValue)
    {
        Controls.Add(UiTheme.Label(caption, 24, top, 195, 27, 10, true));
        var input = UiTheme.Input(235, top - 2, 245, "Укажите значение");
        input.AccessibleName = caption;
        input.Text = initialValue?.ToString(CultureInfo.CurrentCulture) ?? string.Empty;
        Controls.Add(input);
        return input;
    }

    private void Accept()
    {
        if (string.IsNullOrWhiteSpace(_name.Text))
        {
            MessageBox.Show(this, "Введите название продукта.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _name.Focus();
            return;
        }
        if (!TryReadNutritionValue(_calories, out double calories) ||
            !TryReadNutritionValue(_protein, out double protein) ||
            !TryReadNutritionValue(_fat, out double fat) ||
            !TryReadNutritionValue(_carbohydrates, out double carbohydrates))
            return;

        Product = new ProductInfo
        {
            Name = _name.Text.Trim(),
            Barcode = _barcode.Text.Trim(),
            CaloriesPer100g = calories,
            ProteinPer100g = protein,
            FatPer100g = fat,
            CarbohydratesPer100g = carbohydrates
        };
        DialogResult = DialogResult.OK;
        Close();
    }

    private bool TryReadNutritionValue(TextBox input, out double value)
    {
        string text = input.Text.Trim();
        if ((double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
             double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) &&
            double.IsFinite(value) && value >= 0)
            return true;

        MessageBox.Show(this, "Заполните все значения КБЖУ неотрицательными числами.",
            "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
        input.Focus();
        return false;
    }
}
