using Calorator.BusinessLogic.Models;
using Calorator.BusinessLogic.Services;

namespace Calorator.BusinessLogic.Tests;

public sealed class NutritionCalculatorTests
{
    private static ProductData ValidProduct => new("Творог", "04640009499755", 121, 48, 15, 9);

    [Fact]
    public void CompleteProduct_TrimsTextAndPreservesLeadingZeroInBarcode()
    {
        var product = ValidProduct with { Name = "  Творог  ", Barcode = " 04640009499755 " };

        ProductSnapshot result = NutritionCalculator.CompleteProduct(product);

        Assert.Equal("Творог", result.Name);
        Assert.Equal("04640009499755", result.Barcode);
        Assert.Equal(121, result.CaloriesPer100g);
        Assert.Equal(48, result.ProteinPer100g);
        Assert.Equal(15, result.FatPer100g);
        Assert.Equal(9, result.CarbohydratesPer100g);
    }

    [Fact]
    public void CompleteProduct_AcceptsKnownZerosAndMissingBarcode()
    {
        var product = new ProductData("Вода", "   ", 0, 0, 0, 0);

        ProductSnapshot result = NutritionCalculator.CompleteProduct(product);

        Assert.Null(result.Barcode);
        Assert.Equal(0, result.CaloriesPer100g);
        Assert.Equal(0, result.ProteinPer100g);
        Assert.Equal(0, result.FatPer100g);
        Assert.Equal(0, result.CarbohydratesPer100g);
    }

    [Fact]
    public void CompleteProduct_RejectsNullProduct()
    {
        Assert.Throws<ArgumentNullException>(() => NutritionCalculator.CompleteProduct(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t ")]
    [InlineData(null)]
    public void CompleteProduct_RejectsBlankName(string? name)
    {
        Assert.Throws<ArgumentException>(() =>
            NutritionCalculator.CompleteProduct(ValidProduct with { Name = name! }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CompleteProduct_RequiresEveryNutrient(int missingField)
    {
        ProductData product = missingField switch
        {
            0 => ValidProduct with { CaloriesPer100g = null },
            1 => ValidProduct with { ProteinPer100g = null },
            2 => ValidProduct with { FatPer100g = null },
            _ => ValidProduct with { CarbohydratesPer100g = null }
        };

        Assert.Throws<InvalidOperationException>(() => NutritionCalculator.CompleteProduct(product));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void CompleteProduct_RejectsInvalidNutrientValues(double invalidValue)
    {
        ProductData[] products =
        [
            ValidProduct with { CaloriesPer100g = invalidValue },
            ValidProduct with { ProteinPer100g = invalidValue },
            ValidProduct with { FatPer100g = invalidValue },
            ValidProduct with { CarbohydratesPer100g = invalidValue }
        ];

        foreach (ProductData product in products)
            Assert.Throws<ArgumentOutOfRangeException>(() => NutritionCalculator.CompleteProduct(product));
    }

    [Theory]
    [InlineData(100, 121, 48, 15, 9)]
    [InlineData(150, 181.5, 72, 22.5, 13.5)]
    [InlineData(25, 30.25, 12, 3.75, 2.25)]
    public void CalculatePortion_ScalesAllNutrientsByGramsOver100(
        double grams, double calories, double protein, double fat, double carbohydrates)
    {
        ProductSnapshot product = NutritionCalculator.CompleteProduct(ValidProduct);

        NutritionValues result = NutritionCalculator.CalculatePortion(product, grams);

        Assert.Equal(calories, result.Calories, 10);
        Assert.Equal(protein, result.Protein, 10);
        Assert.Equal(fat, result.Fat, 10);
        Assert.Equal(carbohydrates, result.Carbohydrates, 10);
    }

    [Fact]
    public void CalculatePortion_RejectsNullSnapshot()
    {
        Assert.Throws<ArgumentNullException>(() => NutritionCalculator.CalculatePortion(null!, 100));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void CalculatePortion_RejectsInvalidMass(double grams)
    {
        ProductSnapshot product = NutritionCalculator.CompleteProduct(ValidProduct);

        Assert.Throws<ArgumentOutOfRangeException>(() => NutritionCalculator.CalculatePortion(product, grams));
    }

    [Fact]
    public void CalculatePortion_ValidatesSnapshotsPassedDirectly()
    {
        ProductSnapshot valid = NutritionCalculator.CompleteProduct(ValidProduct);
        Assert.Throws<ArgumentException>(() =>
            NutritionCalculator.CalculatePortion(valid with { Name = "  " }, 100));

        ProductSnapshot[] invalid =
        [
            valid with { CaloriesPer100g = -1 },
            valid with { ProteinPer100g = double.NaN },
            valid with { FatPer100g = double.PositiveInfinity },
            valid with { CarbohydratesPer100g = double.NegativeInfinity }
        ];

        foreach (ProductSnapshot product in invalid)
            Assert.Throws<ArgumentOutOfRangeException>(() => NutritionCalculator.CalculatePortion(product, 100));
    }

    [Fact]
    public void CalculatePortion_RejectsOverflowInsteadOfReturningInfinity()
    {
        ProductSnapshot product = NutritionCalculator.CompleteProduct(ValidProduct) with
        {
            CaloriesPer100g = double.MaxValue
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => NutritionCalculator.CalculatePortion(product, 200));
    }

    [Fact]
    public void NutritionValues_AddsEachComponent()
    {
        NutritionValues sum = NutritionValues.Zero + new NutritionValues(100, 10, 2, 5)
            + new NutritionValues(50, 3, 1, 7);

        Assert.Equal(new NutritionValues(150, 13, 3, 12), sum);
    }
}
