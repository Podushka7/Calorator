using Calorator.Interface.Services;

namespace Calorator.Interface.UI;

internal sealed class OneCSettingsDialog : Form
{
    private readonly InterfaceController _controller;
    private readonly TextBox _url;
    private readonly Label _error;
    private readonly Button _save;
    private readonly Button _cancel;
    private bool _saving;

    public OneCSettingsDialog(InterfaceController controller, string template)
    {
        UiTheme.BeginDpiLayout(this);
        _controller = controller;
        Text = "Администрирование 1С";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(590, 242);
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
        for (int row = 0; row < 4; row++)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var caption = UiTheme.FitLabel("Адрес запроса к 1С", 0, 0, bold: true);
        caption.Margin = new Padding(0, 0, 0, 6);
        layout.Controls.Add(caption, 0, 0);

        _url = UiTheme.Input(0, 0, 0, "http://localhost/Base/hs/catalog/get_product/{barcode}");
        _url.AccessibleName = caption.Text;
        _url.Text = template;
        _url.Dock = DockStyle.Top;
        _url.Margin = new Padding(0, 0, 0, 8);
        layout.Controls.Add(_url, 0, 1);

        var help = UiTheme.FitLabel("При запросе Calorator подставит штрихкод вместо {barcode}.",
            0, 0, color: UiTheme.Muted);
        help.Dock = DockStyle.Fill;
        help.Margin = new Padding(0, 0, 0, 8);
        layout.Controls.Add(help, 0, 2);

        _error = UiTheme.FitLabel("", 0, 0, color: Color.Firebrick);
        _error.Dock = DockStyle.Fill;
        _error.Margin = new Padding(0, 0, 0, 8);
        layout.Controls.Add(_error, 0, 3);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = Padding.Empty
        };
        _save = UiTheme.Button("Сохранить", 0, 0, 140);
        _save.Margin = Padding.Empty;
        _save.Click += async (_, _) => await SaveAsync();
        actions.Controls.Add(_save);
        _cancel = UiTheme.Button("Отмена", 0, 0, 125, primary: false);
        _cancel.Margin = new Padding(0, 0, 12, 0);
        _cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(_cancel);
        layout.Controls.Add(actions, 0, 4);

        Controls.Add(layout);
        AcceptButton = _save;
        CancelButton = _cancel;
        ResumeLayout(true);
    }

    private async Task SaveAsync()
    {
        if (_saving) return;

        _saving = true;
        _save.Enabled = false;
        _cancel.Enabled = false;
        _url.ReadOnly = true;
        _error.Text = "";
        try
        {
            await _controller.SaveOneCUrlTemplate(_url.Text.Trim());
        }
        catch (Exception ex)
        {
            _error.Text = ex.Message;
            _url.Focus();
            return;
        }
        finally
        {
            _saving = false;
            _save.Enabled = true;
            _cancel.Enabled = true;
            _url.ReadOnly = false;
        }

        DialogResult = DialogResult.OK;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_saving && e.CloseReason == CloseReason.UserClosing)
            e.Cancel = true;
        base.OnFormClosing(e);
    }
}
