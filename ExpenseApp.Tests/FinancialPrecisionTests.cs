using System.Globalization;
using ExpenseApp.Classes;
using ExpenseApp.Models;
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

    [Fact]
    public void ExpenseSummaryLogic_ComputesExactDayMonthYearTotalsAndDynamicYears()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"ExpenseSummaryTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "summary.db");

        try
        {
            DatabaseInitializer.Initialize(dbPath);
            using (var db = new DBContext(dbPath))
            {
                db.DetailItems.AddRange(
                    new DetailItem { ParentID = 1, Date = new DateTime(2023, 5, 10, 9, 0, 0), Amount = 10.10m, Note = "أ" },
                    new DetailItem { ParentID = 1, Date = new DateTime(2026, 12, 16, 10, 0, 0), Amount = 0.10m, Note = "ب" },
                    new DetailItem { ParentID = 2, Date = new DateTime(2026, 12, 16, 18, 0, 0), Amount = 0.20m, Note = "ج" },
                    new DetailItem { ParentID = 3, Date = new DateTime(2026, 12, 1, 12, 0, 0), Amount = 99.70m, Note = "د" },
                    new DetailItem { ParentID = 4, Date = new DateTime(2026, 1, 15, 12, 0, 0), Amount = 100.00m, Note = "هـ" }
                );
                db.SaveChanges();
            }

            using (var db = new DBContext(dbPath))
            {
                Assert.Equal(0.30m, ExpenseSummaryLogic.GetDayTotal(db, new DateTime(2026, 12, 16)));
                Assert.Equal(100.00m, ExpenseSummaryLogic.GetMonthTotal(db, 2026, 12));
                Assert.Equal(200.00m, ExpenseSummaryLogic.GetYearTotal(db, 2026));

                var years = ExpenseSummaryLogic.GetAvailableYears(db, new DateTime(2026, 12, 16));
                Assert.Equal([2026, 2023], years);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
                try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
