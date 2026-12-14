using Calorator.Interface.Models;
using Calorator.Interface.Services;

namespace Calorator.Interface.UI;

public sealed class SettingsPage : UserControl
{
    private readonly InterfaceController _controller;
    private readonly TextBox _displayName;
    private readonly CheckBox _hasGoal;
    private readonly NumericUpDown _calorieGoal;
    private readonly Label _saved;
    private readonly Label _account;
    private readonly TextBox _login;
    private readonly TextBox _password;
    private readonly Button _signOut;
    private readonly Button _register;
    private readonly Button _signIn;
    private readonly Button _oneCAdministration;

    public SettingsPage(InterfaceController controller)
    {
        _controller = controller;
        Dock = DockStyle.Fill;
        BackColor = UiTheme.Background;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(28, 24, 28, 24),
            ColumnCount = 1, RowCount = 2, BackColor = UiTheme.Background
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(layout);

        layout.Controls.Add(UiTheme.PageHeading("Настройки", "Дневная цель и учётная запись"), 0, 0);

        var card = new Panel
        {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White, Margin = Padding.Empty, AutoScroll = true
        };
        layout.Controls.Add(card, 0, 1);
        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Padding = new Padding(24, 18, 24, 20),
            Margin = Padding.Empty
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.Controls.Add(fields);

        void AddRow(Control row, int top = 0, int bottom = 8)
        {
            row.Margin = new Padding(0, top, 0, bottom);
            int rowIndex = fields.RowCount++;
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.Controls.Add(row, 0, rowIndex);
        }

        AddRow(UiTheme.FitLabel("Личные настройки", 0, 0, 17, true), bottom: 12);
        var displayNameLabel = UiTheme.FitLabel("Отображаемое имя", 0, 0, bold: true);
        AddRow(displayNameLabel, bottom: 4);
        _displayName = UiTheme.Input(0, 0, 410, "Как к вам обращаться");
        _displayName.AccessibleName = displayNameLabel.Text;
        _displayName.Dock = DockStyle.Top;
        AddRow(_displayName, bottom: 16);

        AddRow(UiTheme.FitLabel("Дневная цель по калориям (необязательно)", 0, 0, bold: true), bottom: 4);
        _hasGoal = new CheckBox
        {
            AutoSize = true, Text = "Указать цель",
            Font = UiTheme.Regular, BackColor = Color.White
        };
        _calorieGoal = new NumericUpDown
        {
            Width = 148, Minimum = 1, Maximum = 20000,
            Value = 1, Font = UiTheme.Regular, Enabled = false
        };
        _hasGoal.CheckedChanged += (_, _) => _calorieGoal.Enabled = _hasGoal.Checked;
        AddRow(FlowRow(_hasGoal, _calorieGoal), bottom: 16);

        var save = ActionButton("Сохранить настройки", 225);
        save.Click += async (_, _) => await SaveAsync();
        var estimate = ActionButton("Рассчитать норму", 210, primary: false);
        estimate.Click += (_, _) => EstimateGoal();
        AddRow(FlowRow(save, estimate), bottom: 4);
        _saved = UiTheme.FitLabel("", 0, 0, color: UiTheme.Accent);
        AddRow(_saved, bottom: 0);

        AddRow(UiTheme.FitLabel("Учётная запись", 0, 0, 17, true), top: 16, bottom: 6);
        _account = UiTheme.FitLabel("", 0, 0, color: UiTheme.Muted);
        AddRow(_account);
        var credentials = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 2
        };
        credentials.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        credentials.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        credentials.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        credentials.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _login = AddCredentialRow(credentials, 0, "Логин", "Введите логин");
        _password = AddCredentialRow(credentials, 1, "Пароль", "Введите пароль");
        _password.UseSystemPasswordChar = true;
        AddRow(credentials);

        _register = ActionButton("Регистрация", 170);
        _register.Click += async (_, _) => await RunAccountActionAsync(() =>
            _controller.Register(_login.Text, _password.Text));
        _signIn = ActionButton("Войти", 120, primary: false);
        _signIn.Click += async (_, _) => await RunAccountActionAsync(() =>
            _controller.SignIn(_login.Text, _password.Text));
        _signOut = ActionButton("Выйти", 120, primary: false);
        _signOut.Click += async (_, _) =>
        {
            try
            {
                await _controller.SignOut();
                _login.Clear();
                _password.Clear();
                await LoadSettings();
            }
            catch (Exception ex) { UiTheme.Error(this, ex); }
        };
        AddRow(FlowRow(_register, _signIn, _signOut));
        var guestHint = UiTheme.FitLabel(
            "Гостевой дневник сохраняется. При регистрации его записи переходят в новую учётную запись.",
            0, 0, 9, color: UiTheme.Muted);
        AddRow(guestHint, bottom: 0);

        _oneCAdministration = ActionButton("Администрирование 1С", 220, primary: false);
        _oneCAdministration.Visible = false;
        _oneCAdministration.Click += async (_, _) => await OpenOneCSettingsAsync();
        AddRow(_oneCAdministration, top: 16, bottom: 0);

        // The text should wrap within the scrollable card instead of widening it.
        void FitLongLabels()
        {
            int width = Math.Max(1, fields.ClientSize.Width - fields.Padding.Horizontal);
            foreach (Label label in new[] { _saved, _account, guestHint })
                if (label.MaximumSize.Width != width)
                    label.MaximumSize = new Size(width, 0);
        }
        fields.ClientSizeChanged += (_, _) => FitLongLabels();
        FitLongLabels();
    }

    private static FlowLayoutPanel FlowRow(params Control[] controls)
    {
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        foreach (Control control in controls)
        {
            control.Margin = new Padding(0, 0, 12, 4);
            flow.Controls.Add(control);
        }
        return flow;
    }

    private static Button ActionButton(string caption, int width, bool primary = true)
    {
        var button = UiTheme.Button(caption, 0, 0, width, primary: primary);
        button.MinimumSize = button.Size;
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.Padding = new Padding(10, 4, 10, 4);
        return button;
    }

    private static TextBox AddCredentialRow(TableLayoutPanel credentials, int row, string caption, string placeholder)
    {
        var label = UiTheme.FitLabel(caption, 0, 0, bold: true);
        label.Anchor = AnchorStyles.Left;
        label.Margin = new Padding(0, 0, 18, 8);
        credentials.Controls.Add(label, 0, row);
        var input = UiTheme.Input(0, 0, 280, placeholder);
        input.AccessibleName = caption;
        input.Dock = DockStyle.Top;
        input.Margin = new Padding(0, 0, 0, 8);
        credentials.Controls.Add(input, 1, row);
        return input;
    }

    public Task RefreshAsync() => LoadSettings();

    public async Task LoadSettings()
    {
        try
        {
            _oneCAdministration.Visible = _controller.CurrentAccount.IsAdministrator;
            AppSettings settings = await _controller.LoadSettings();
            _displayName.Text = settings.DisplayName;
            _hasGoal.Checked = settings.DailyCalorieGoal.HasValue;
            _calorieGoal.Value = settings.DailyCalorieGoal.HasValue
                ? Math.Clamp((decimal)settings.DailyCalorieGoal.Value, _calorieGoal.Minimum, _calorieGoal.Maximum)
                : 1;
            AccountStatus account = _controller.CurrentAccount;
            _account.Text = account.IsGuest ? "Сейчас вы работаете как гость." : $"Вы вошли как {account.Login}.";
            _signOut.Enabled = !account.IsGuest;
            _register.Enabled = account.IsGuest;
            _signIn.Enabled = account.IsGuest;
            _login.Enabled = account.IsGuest;
            _password.Enabled = account.IsGuest;
            _saved.Text = "";
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    public async Task SaveCalorieGoal(double? calories)
    {
        await _controller.SaveSettings(new AppSettings
        {
            DisplayName = _displayName.Text.Trim(),
            DailyCalorieGoal = calories
        });
    }

    private async Task SaveAsync()
    {
        try
        {
            await SaveCalorieGoal(_hasGoal.Checked ? (double)_calorieGoal.Value : null);
            _saved.Text = "Настройки сохранены между запусками";
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    private async Task RunAccountActionAsync(Func<Task<AccountStatus>> action)
    {
        try
        {
            await action();
            _password.Clear();
            await LoadSettings();
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    private async Task OpenOneCSettingsAsync()
    {
        if (!_controller.CurrentAccount.IsAdministrator) return;

        _oneCAdministration.Enabled = false;
        try
        {
            string template = await _controller.GetOneCUrlTemplate();
            if (IsDisposed || !Visible || !_controller.CurrentAccount.IsAdministrator) return;

            using var dialog = new OneCSettingsDialog(_controller, template);
            dialog.ShowDialog(FindForm());
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
        finally
        {
            if (!IsDisposed) _oneCAdministration.Enabled = true;
        }
    }

    private void EstimateGoal()
    {
        using var dialog = new EnergyGoalDialog(_controller);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.TargetCalories is not double goal) return;
        _hasGoal.Checked = true;
        _calorieGoal.Value = Math.Clamp((decimal)goal, _calorieGoal.Minimum, _calorieGoal.Maximum);
        _saved.Text = "Нажмите «Сохранить настройки»";
    }
}
