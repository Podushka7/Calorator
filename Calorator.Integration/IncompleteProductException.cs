namespace Calorator.Integration;

/// <summary>Signals that 1C returned a product with one or more unknown nutrient values.</summary>
public sealed class IncompleteProductException : InvalidOperationException
{
    public NutritionApp.BarcodeRecognition.ProductInfo Product { get; }

    public IncompleteProductException(NutritionApp.BarcodeRecognition.ProductInfo product)
        : base("У продукта не указана часть КБЖУ. Дополните данные перед добавлением в дневник.")
    {
        Product = product;
    }
}
