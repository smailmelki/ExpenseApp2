using System.Globalization;
using ExpenseApp.Classes;
using Xunit;

namespace ExpenseApp.Tests;

public class FinancialPrecisionTests
{
    [Fact]
    public void DecimalArithmetic_ExactFinancialCalculations()
    {
        Assert.Equal(0.30m, 0.10m + 0.20m);
        Assert.Equal(200.00m, 125.50m + 74.50m);
        Assert.Equal(800.15m, 1000.25m - 200.10m);
        Assert.Equal(0.00m, AmountHelper.CalculateRemaining(500.00m, 500.00m));
    }

    [Theory]
    [InlineData("0.10", 0.10)]
    [InlineData("0,10", 0.10)]
    [InlineData("125.50", 125.50)]
    [InlineData("125,50", 125.50)]
    [InlineData("1000.25", 1000.25)]
    [InlineData("1000,25", 1000.25)]
    [InlineData("999999999.99", 999999999.99)]
    [InlineData("١٢٥.٥٠", 125.50)]
    [InlineData("١٢٥,٥٠", 125.50)]
    public void TryParseAmount_SupportsDotAndCommaAcrossCultures(string input, decimal expected)
    {
        string[] cultures = ["en-US", "fr-FR", "ar-DZ", "de-DE"];
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            foreach (var cultureName in cultures)
            {
                CultureInfo.CurrentCulture = new CultureInfo(cultureName);
                bool ok = AmountHelper.TryParseAmount(input, out decimal actual);
                Assert.True(ok, $"Failed for '{input}' under culture '{cultureName}'");
                Assert.Equal(expected, actual);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.00")]
    [InlineData("-10.50")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12.34.56")]
    [InlineData("1,234.56")]
    public void TryParseAmount_RejectsZeroWhenDisallowedAndInvalidValues(string input)
    {
        bool ok = AmountHelper.TryParseAmount(input, out _, allowZero: false);
        Assert.False(ok);
    }

    [Fact]
    public void TryParseAmount_AllowsZeroForBudgetWhenConfigured()
    {
        Assert.True(AmountHelper.TryParseAmount("0", out decimal zero, allowZero: true));
        Assert.Equal(0m, zero);
        Assert.Equal(0m, AmountHelper.ParseBudget("invalid"));
        Assert.Equal(1500.75m, AmountHelper.ParseBudget("1500,75"));
    }
}
