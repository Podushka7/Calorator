using Calorator.BusinessLogic.Models;
using Calorator.Interface.Models;
using Calorator.Interface.Services;

namespace Calorator.Interface.UI;

/// <summary>Optional maintenance estimate; profile values are not registration fields.</summary>
public sealed class EnergyGoalDialog : Form
{
    private readonly InterfaceController _controller;
    private readonly ComboBox _sex;
    private readonly NumericUpDown _age;
    private readonly NumericUpDown _height;
    private readonly NumericUpDown _weight;
    private readonly ComboBox _activity;
    private readonly NumericUpDown _adjustment;
    private readonly Label _result;

    public double? TargetCalories { get; private set; }

    public EnergyGoalDialog(InterfaceController controller)
    {
        UiTheme.BeginDpiLayout(this);
        _controller = controller;
        Text = "Расчёт поддерживающей нормы";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(510, 486);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UiTheme.Background;
        Font = UiTheme.Regular;
        Controls.Add(UiTheme.Label("Оценка для взрослых", 24, 18, 450, 36, 17, true));
        Controls.Add(UiTheme.Label("Укажите параметры для формулы. Они не входят в регистрацию.",
            24, 57, 455, 34, 9, false, UiTheme.Muted));

        _sex = AddCombo("Пол для формулы", 100, ["Мужской", "Женский"]);
        _age = AddNumber("Возраст, лет", 146, 18, 120, 25);
        _height = AddNumber("Рост, см", 192, 50, 250, 175);
        _weight = AddNumber("Масса, кг", 238, 20, 500, 70);
        _activity = AddCombo("Активность", 284,
        [
            new ActivityOption("Минимальная", ActivityLevel.Sedentary),
            new ActivityOption("Низкая", ActivityLevel.Light),
            new ActivityOption("Умеренная", ActivityLevel.Moderate),
            new ActivityOption("Высокая", ActivityLevel.High),
            new ActivityOption("Очень высокая", ActivityLevel.VeryHigh)
        ]);
        _adjustment = AddNumber("Поправка, ккал", 330, -5000, 5000, 0);
        Controls.Add(UiTheme.Label("Для похудения укажите отрицательную поправку; для набора — положительную.",
            24, 368, 460, 28, 9, false, UiTheme.Muted));
        _result = UiTheme.Label("", 24, 397, 455, 28, 10, true);
        Controls.Add(_result);

        var apply = UiTheme.Button("Применить цель", 295, 430, 185);
        apply.Click += (_, _) => Calculate();
        Controls.Add(apply);
        var cancel = UiTheme.Button("Отмена", 115, 430, 165, primary: false);
        cancel.DialogResult = DialogResult.Cancel;
        Controls.Add(cancel);
        AcceptButton = apply;
        CancelButton = cancel;
        ResumeLayout(true);
    }

    private ComboBox AddCombo(string caption, int top, object[] choices)
    {
        Controls.Add(UiTheme.Label(caption, 24, top + 3, 185, 27, 10, true));
        var combo = new ComboBox
        {
            Left = 215, Top = top, Width = 265, DropDownStyle = ComboBoxStyle.DropDownList,
            Font = UiTheme.Regular, AccessibleName = caption
        };
        combo.Items.AddRange(choices);
        combo.SelectedIndex = 0;
        Controls.Add(combo);
        return combo;
    }

    private NumericUpDown AddNumber(string caption, int top, decimal min, decimal max, decimal initial)
    {
        Controls.Add(UiTheme.Label(caption, 24, top + 3, 185, 27, 10, true));
        var input = new NumericUpDown
        {
            Left = 215, Top = top, Width = 265, Minimum = min, Maximum = max,
            Value = initial, DecimalPlaces = caption.Contains("ккал") || caption.Contains("Возраст") ? 0 : 1,
            Font = UiTheme.Regular
        };
        Controls.Add(input);
        return input;
    }

    private void Calculate()
    {
        try
        {
            if (_activity.SelectedItem is not ActivityOption activity)
                throw new InvalidOperationException("Выберите уровень активности.");

            EnergyGoalResult estimate = _controller.EstimateEnergyGoal(new EnergyGoalInput(
                Female: _sex.SelectedIndex == 1,
                AgeYears: (int)_age.Value,
                HeightCm: (double)_height.Value,
                WeightKg: (double)_weight.Value,
                ActivityLevel: activity.Level,
                AdjustmentCalories: (double)_adjustment.Value));
            TargetCalories = estimate.TargetCalories;
            _result.Text = $"Поддержание: {estimate.MaintenanceCalories:F0} ккал; цель: {estimate.TargetCalories:F0} ккал";
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    private sealed record ActivityOption(string Label, ActivityLevel Level)
    {
        public override string ToString() => Label;
    }
}
