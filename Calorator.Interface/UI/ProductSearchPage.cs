using Calorator.Interface.Models;
using Calorator.Interface.Services;
using Calorator.Integration;

namespace Calorator.Interface.UI;

public sealed class ProductSearchPage : UserControl
{
    private readonly InterfaceController _controller;
    private readonly Func<Task> _goDiary;
    private readonly TextBox _query;
    private readonly TextBox _barcode;
    private readonly DataGridView _grid;
    private readonly Label _help;
    private readonly ProductLookup _lookup;

    public ProductSearchPage(InterfaceController controller, Func<Task> goDiary)
    {
        _controller = controller;
        _goDiary = goDiary;
        Dock = DockStyle.Fill;
        BackColor = UiTheme.Background;

        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(28, 24, 28, 24),
            Margin = Padding.Empty,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = UiTheme.Background
        };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(page);

        page.Controls.Add(UiTheme.PageHeading("Поиск продуктов",
            "Найдите продукт, считайте код с фотографии или создайте запись вручную."), 0, 0);

        var filters = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        filters.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(filters, 0, 1);

        var nameGroup = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0) };
        nameGroup.Controls.Add(UiTheme.FitLabel("Название продукта", 0, 5, bold: true));
        var nameRow = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 62, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 4, 0, 12) };
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        nameGroup.Controls.Add(nameRow);
        _query = UiTheme.Input(0, 0, 300, "Например, яблоко");
        _query.Dock = DockStyle.Fill;
        _query.Margin = new Padding(0, 3, 10, 0);
        nameRow.Controls.Add(_query, 0, 0);
        var find = UiTheme.Button("Найти", 0, 0, 125);
        find.Dock = DockStyle.Fill;
        find.Margin = new Padding(0, 0, 0, 0);
        find.Click += async (_, _) => await SearchAsync();
        nameRow.Controls.Add(find, 1, 0);
        _query.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await SearchAsync(); } };
        filters.Controls.Add(nameGroup, 0, 0);

        var barcodeGroup = new Panel { Dock = DockStyle.Fill, Margin = new Padding(12, 0, 0, 0) };
        barcodeGroup.Controls.Add(UiTheme.FitLabel("Штрихкод", 0, 5, bold: true));
        var barcodeRow = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 62, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 4, 0, 12) };
        barcodeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barcodeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 152));
        barcodeGroup.Controls.Add(barcodeRow);
        _barcode = UiTheme.Input(0, 0, 265, "Цифры на упаковке");
        _barcode.Dock = DockStyle.Fill;
        _barcode.Margin = new Padding(0, 3, 10, 0);
        barcodeRow.Controls.Add(_barcode, 0, 0);
        var barcodeButton = UiTheme.Button("Распознать", 0, 0, 148, primary: false);
        barcodeButton.Dock = DockStyle.Fill;
        barcodeButton.Margin = Padding.Empty;
        barcodeButton.Click += async (_, _) => await SearchByBarcode(_barcode.Text);
        barcodeRow.Controls.Add(barcodeButton, 1, 0);
        filters.Controls.Add(barcodeGroup, 1, 0);

        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(14),
            Margin = Padding.Empty,
            ColumnCount = 1,
            RowCount = 2
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        page.Controls.Add(card, 0, 2);
        _grid = UiTheme.Grid(0, 0, 0, 0);
        _grid.Dock = DockStyle.Fill;
        UiTheme.AddGridColumn(_grid, "name", "Продукт", typeof(string));
        UiTheme.AddGridColumn(_grid, "barcode", "Штрихкод", typeof(string));
        UiTheme.AddGridColumn(_grid, "calories", "Ккал / 100 г", typeof(double), "F0");
        UiTheme.AddGridColumn(_grid, "protein", "Белки, г", typeof(double), "F1");
        UiTheme.AddGridColumn(_grid, "fat", "Жиры, г", typeof(double), "F1");
        UiTheme.AddGridColumn(_grid, "carbs", "Углеводы, г", typeof(double), "F1");
        _grid.Columns["name"]!.FillWeight = 180;
        _grid.Columns["name"]!.MinimumWidth = 180;
        _grid.HandleCreated += (_, _) => _grid.Columns["barcode"]!.MinimumWidth =
            TextRenderer.MeasureText(new string('0', 14), _grid.Font).Width + _grid.LogicalToDeviceUnits(12);
        foreach (var key in new[] { "calories", "protein", "fat", "carbs" })
            _grid.Columns[key]!.MinimumWidth = 90;
        _grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0) await AddSelectedAsync();
        };
        _grid.SelectionChanged += (_, _) =>
        {
            if (_grid.SelectedRows.Count > 0 && _grid.SelectedRows[0].Tag is ProductInfo product)
                ShowNutrition(product);
        };
        card.Controls.Add(_grid, 0, 0);
        _help = UiTheme.Label("Выберите продукт в таблице и нажмите «Добавить в дневник».", 0, 0, 850, 27, 10, false, UiTheme.Muted);
        _help.Dock = DockStyle.Fill;
        _help.Margin = new Padding(2, 10, 2, 0);
        _help.TextAlign = ContentAlignment.MiddleLeft;
        card.Controls.Add(_help, 0, 1);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0), Margin = Padding.Empty,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        var add = SearchAction("+ Добавить в дневник", primary: true);
        add.Click += async (_, _) => await AddSelectedAsync();
        actions.Controls.Add(add);
        var photo = SearchAction("Выбрать фото штрихкода");
        photo.Click += async (_, _) => await SelectPhoto();
        actions.Controls.Add(photo);
        var create = SearchAction("Создать продукт");
        create.Click += async (_, _) => await CreateProductAsync();
        actions.Controls.Add(create);
        var save = SearchAction("Сохранить в каталог");
        save.Click += async (_, _) => await SaveSelectedAsync();
        actions.Controls.Add(save);
        page.Controls.Add(actions, 0, 3);

        _lookup = new ProductLookup(this);
        _query.TextChanged += async (_, _) => await SearchAsync(waitForTyping: true);
        VisibleChanged += (_, _) =>
        {
            if (!Visible)
                _lookup.Cancel();
        };
        Disposed += (_, _) => _lookup.Cancel();
    }

    public Task RefreshAsync() => SearchAsync();

    private static Button SearchAction(string text, bool primary = false)
    {
        var button = UiTheme.Button(text, 0, 0, primary: primary);
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = new Size(0, 36);
        button.Padding = new Padding(12, 0, 12, 0);
        button.Margin = new Padding(0, 0, 8, 6);
        return button;
    }

    private Task SearchAsync(bool waitForTyping = false)
    {
        string query = _query.Text;
        _grid.ClearSelection();

        return _lookup.RunAsync(async ct =>
        {
            var products = await _controller.SearchProducts(query, ct);
            ct.ThrowIfCancellationRequested();
            ShowProducts(products);
            _help.Text = products.Count == 0 ? "Ничего не найдено." : $"Найдено продуктов: {products.Count}. Выберите строку для добавления в дневник.";
        }, waitForTyping);
    }

    public async Task SearchByBarcode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            MessageBox.Show(FindForm(), "Введите штрихкод продукта.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        await RunCatalogLookupAsync(async ct =>
        {
            var product = await _controller.FindByBarcode(code, ct);
            ct.ThrowIfCancellationRequested();
            ShowProducts(product is null ? [] : [product]);
            _help.Text = product is null ? "Продукт с этим штрихкодом не найден." : "Продукт найден по штрихкоду.";
        });
    }

    public async Task SelectPhoto()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Выберите фотографию штрихкода",
            Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp|Все файлы|*.*"
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        await RunCatalogLookupAsync(async ct =>
        {
            var product = await _controller.RecognizeByPhoto(dialog.FileName, ct);
            ct.ThrowIfCancellationRequested();
            if (product is not null)
            {
                ShowProducts([product]);
                _help.Text = "Результат распознавания получен.";
            }
            else
            {
                _help.Text = "Штрихкод прочитан, но продукт не найден в каталоге 1С.";
            }
        });
    }

    private Task RunCatalogLookupAsync(Func<CancellationToken, Task> lookup) =>
        _lookup.RunAsync(async ct =>
        {
            try { await lookup(ct); }
            catch (IncompleteProductException ex) when (!ct.IsCancellationRequested) { CompleteProduct(ex); }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                MessageBox.Show(FindForm(), "Сервис 1С не ответил за 4 секунды.", "Calorator",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (HttpRequestException) when (!ct.IsCancellationRequested)
            {
                MessageBox.Show(FindForm(), "Не удалось получить продукт из сервиса 1С. Проверьте адрес и доступность сервера.",
                    "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        });

    private void CompleteProduct(IncompleteProductException error)
    {
        using var dialog = new ManualProductDialog(error.Product);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Product is null)
        {
            _help.Text = "Данные продукта не дополнены; запись в дневник не добавлена.";
            return;
        }
        ShowProducts([dialog.Product]);
        _help.Text = "КБЖУ дополнены. Выберите продукт и укажите порцию для добавления в дневник.";
    }

    private async Task CreateProductAsync()
    {
        using var dialog = new ManualProductDialog();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Product is null) return;
        ProductInfo product = dialog.Product;
        await _lookup.RunAsync(async ct =>
        {
            ProductInfo saved = await _controller.SavePersonalProduct(product);
            ct.ThrowIfCancellationRequested();
            ShowProducts([saved]);
            _help.Text = "Продукт создан и сохранён в личном каталоге.";
        });
    }

    private async Task SaveSelectedAsync()
    {
        if (_lookup.IsRunning) return;
        if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not ProductInfo product)
        {
            MessageBox.Show(FindForm(), "Сначала выберите продукт в таблице.", "Calorator",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            await _controller.SavePersonalProduct(product);
            _help.Text = "Продукт сохранён в личном каталоге для повторного выбора.";
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }

    public void ShowNutrition(ProductInfo product)
    {
        _help.Text = $"{product.Name}: {product.CaloriesPer100g:F0} ккал · Б {product.ProteinPer100g:F1} г · Ж {product.FatPer100g:F1} г · У {product.CarbohydratesPer100g:F1} г на 100 г";
    }

    private void ShowProducts(IEnumerable<ProductInfo> products)
    {
        _grid.Rows.Clear();
        foreach (var product in products)
        {
            int row = _grid.Rows.Add(product.Name, product.Barcode, product.CaloriesPer100g,
                product.ProteinPer100g, product.FatPer100g, product.CarbohydratesPer100g);
            _grid.Rows[row].Tag = product;
        }
        UiTheme.RestoreGridSort(_grid);
        _grid.ClearSelection();
    }

    private async Task AddSelectedAsync()
    {
        if (_lookup.IsRunning) return;
        if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not ProductInfo product)
        {
            MessageBox.Show(FindForm(), "Сначала выберите продукт в таблице.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dialog = new PortionDialog(product);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            await _controller.AddToDiary(product, dialog.Grams, dialog.MealType, dialog.Date);
            MessageBox.Show(FindForm(), "Продукт добавлен в дневник.", "Calorator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await _goDiary();
        }
        catch (Exception ex) { UiTheme.Error(this, ex); }
    }
}
