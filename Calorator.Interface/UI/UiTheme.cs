using System.ComponentModel;
using System.Drawing;

namespace Calorator.Interface.UI;

internal static class UiTheme
{
    public static readonly Color Navy = Color.FromArgb(21, 35, 55);
    public static readonly Color Accent = Color.FromArgb(0, 117, 122);
    public static readonly Color AccentHover = Color.FromArgb(0, 96, 100);
    public static readonly Color Background = Color.FromArgb(246, 248, 251);
    public static readonly Color Muted = Color.FromArgb(106, 119, 135);
    public static readonly Color Border = Color.FromArgb(222, 228, 236);
    public static readonly Font Regular = new("Segoe UI", 10);
    public static readonly Font Heading = new("Segoe UI Semibold", 21);

    public static void BeginDpiLayout(ContainerControl container)
    {
        container.SuspendLayout();
        container.AutoScaleDimensions = new SizeF(96, 96);
        container.AutoScaleMode = AutoScaleMode.Dpi;
    }

    public static void FitToWorkingArea(Form form, Rectangle area)
    {
        form.MinimumSize = new Size(
            Math.Min(form.MinimumSize.Width, area.Width),
            Math.Min(form.MinimumSize.Height, area.Height));
        if (form.Width > area.Width || form.Height > area.Height)
            form.Size = new Size(Math.Min(form.Width, area.Width), Math.Min(form.Height, area.Height));
        form.Location = new Point(
            Math.Clamp(form.Left, area.Left, area.Right - form.Width),
            Math.Clamp(form.Top, area.Top, area.Bottom - form.Height));
    }

    public static TableLayoutPanel PageHeading(string title, string subtitle)
    {
        var heading = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 14), ColumnCount = 1, RowCount = 2
        };
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        heading.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        heading.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var titleLabel = FitLabel(title, 0, 0, 22, true);
        titleLabel.Dock = DockStyle.Fill;
        titleLabel.Margin = Padding.Empty;
        var subtitleLabel = FitLabel(subtitle, 0, 0, 10, color: Muted);
        subtitleLabel.Dock = DockStyle.Fill;
        subtitleLabel.Margin = new Padding(0, 4, 0, 0);
        heading.Controls.Add(titleLabel, 0, 0);
        heading.Controls.Add(subtitleLabel, 0, 1);
        return heading;
    }

    public static Label Label(string text, int x, int y, int width, int height, int fontSize = 10, bool bold = false, Color? color = null) =>
        new()
        {
            Text = text,
            Left = x, Top = y, Width = width, Height = height,
            Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", fontSize),
            ForeColor = color ?? Navy,
            AutoEllipsis = true
        };

    public static Label FitLabel(string text, int x, int y, int fontSize = 10, bool bold = false, Color? color = null) =>
        new()
        {
            Text = text,
            Left = x,
            Top = y,
            AutoSize = true,
            Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", fontSize),
            ForeColor = color ?? Navy
        };

    public static Button Button(string text, int x, int y, int width = 160, int height = 40, bool primary = true)
    {
        var button = new Button
        {
            Text = text,
            Left = x, Top = y, Width = width, Height = height,
            Font = new Font("Segoe UI Semibold", 10),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Color.White,
            ForeColor = primary ? Color.White : Navy,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.BorderColor = Border;
        return button;
    }

    public static TextBox Input(int x, int y, int width, string placeholder = "") => new()
    {
        Left = x, Top = y, Width = width, Height = 31,
        Font = Regular,
        BorderStyle = BorderStyle.FixedSingle,
        PlaceholderText = placeholder
    };

    public static DateTimePicker DatePicker(int x, int y, int width = 190) => new()
    {
        Left = x, Top = y, Width = width, Height = 34,
        Font = Regular,
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "dd.MM.yyyy",
        RightToLeft = RightToLeft.No,
        Value = DateTime.Today
    };

    public static Panel Card(int x, int y, int width, int height) => new()
    {
        Left = x, Top = y, Width = width, Height = height,
        BackColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle
    };

    public static DataGridView Grid(int x, int y, int width, int height)
    {
        var grid = new DataGridView
        {
            Left = x, Top = y, Width = width, Height = height,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ScrollBars = ScrollBars.Both,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            RowTemplate = { Height = 38 },
            GridColor = Border,
            EnableHeadersVisualStyles = false,
            Font = Regular
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(238, 243, 247);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Navy;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 10);
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(2, 4, 2, 4);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(221, 243, 242);
        grid.DefaultCellStyle.SelectionForeColor = Navy;
        grid.DefaultCellStyle.BackColor = Color.White;
        grid.DefaultCellStyle.ForeColor = Navy;
        grid.SortCompare += (_, args) =>
        {
            if (args.CellValue1 is not string first || args.CellValue2 is not string second)
                return;

            var comparer = args.Column.Name == "barcode"
                ? StringComparer.Ordinal
                : StringComparer.CurrentCultureIgnoreCase;
            args.SortResult = comparer.Compare(first, second);
            args.Handled = true;
        };
        return grid;
    }

    public static void AddGridColumn(
        DataGridView grid, string name, string title, Type valueType, string? format = null)
    {
        var column = new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = title,
            ValueType = valueType,
            SortMode = DataGridViewColumnSortMode.Automatic
        };
        if (format is not null)
            column.DefaultCellStyle.Format = format;
        grid.Columns.Add(column);
    }

    public static void RestoreGridSort(DataGridView grid)
    {
        // Reloading rows keeps the selected sort column but does not sort the new rows.
        if (grid.Rows.Count < 2 || grid.SortedColumn is not { } column || grid.SortOrder == SortOrder.None)
            return;

        var direction = grid.SortOrder == SortOrder.Ascending
            ? ListSortDirection.Ascending
            : ListSortDirection.Descending;
        grid.Sort(column, direction);
    }

    public static void Error(IWin32Window owner, Exception ex)
    {
        MessageBox.Show(owner, ex.Message, "Calorator — ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
