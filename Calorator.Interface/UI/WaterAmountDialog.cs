using Calorator.Interface.Models;

namespace Calorator.Interface.UI;

internal sealed class WaterAmountDialog : Form
{
    public int Milliliters { get; private set; }

    public WaterAmountDialog(WaterRecord entry, int minimum, int maximum)
    {
        UiTheme.BeginDpiLayout(this);
        Text = "Изменить объём воды";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(390, 172);
        BackColor = UiTheme.Background;
        Font = UiTheme.Regular;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20, 16, 20, 16),
            ColumnCount = 1,
            RowCount = 4
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var dateAndTime = UiTheme.FitLabel($"{entry.Date:dd.MM.yyyy}, {entry.Time:HH:mm}", 0, 0, color: UiTheme.Muted);
        dateAndTime.Margin = new Padding(0, 0, 0, 8);
        layout.Controls.Add(dateAndTime, 0, 0);
        var label = UiTheme.FitLabel("Объём, мл", 0, 0, bold: true);
        label.Margin = new Padding(0, 0, 0, 4);
        layout.Controls.Add(label, 0, 1);
        var amount = UiTheme.Input(0, 0, 0);
        amount.AccessibleName = label.Text;
        amount.Text = entry.Milliliters.ToString();
        amount.Dock = DockStyle.Top;
        amount.Margin = Padding.Empty;
        layout.Controls.Add(amount, 0, 2);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Right,
            Margin = Padding.Empty,
            WrapContents = false
        };
        var cancel = UiTheme.Button("Отмена", 0, 0, 120, primary: false);
        cancel.AutoSize = true;
        cancel.Margin = new Padding(0, 0, 8, 0);
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(cancel);
        var save = UiTheme.Button("Сохранить", 0, 0, 136);
        save.AutoSize = true;
        save.Margin = Padding.Empty;
        save.Click += (_, _) =>
        {
            if (!int.TryParse(amount.Text, out int milliliters) || milliliters < minimum || milliliters > maximum)
            {
                MessageBox.Show(this, $"Введите целое число от {minimum} до {maximum} мл.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                amount.SelectAll();
                amount.Focus();
                return;
            }

            Milliliters = milliliters;
            DialogResult = DialogResult.OK;
        };
        actions.Controls.Add(save);
        layout.Controls.Add(actions, 0, 3);

        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
        Shown += (_, _) =>
        {
            amount.Focus();
            amount.SelectAll();
        };
        ResumeLayout(true);
    }
}
