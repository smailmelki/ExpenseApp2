using ExpenseApp.Models;
using Microsoft.EntityFrameworkCore;

namespace ExpenseApp.Classes;

/// <summary>
/// استعلامات وحسابات الملخصات المالية اليومية والشهرية والسنوية بدقة decimal.
/// </summary>
public static class ExpenseSummaryLogic
{
    public static List<int> GetAvailableYears(DBContext db, DateTime? now = null)
    {
        int currentYear = (now ?? DateTime.Today).Year;

        var years = db.DetailItems
            .AsNoTracking()
            .Select(d => d.Date.Year)
            .Distinct()
            .ToList();

        if (!years.Contains(currentYear))
            years.Add(currentYear);

        return years.OrderByDescending(y => y).ToList();
    }

    public static decimal GetDayTotal(DBContext db, DateTime date)
    {
        var dayStart = date.Date;
        var nextDay = dayStart.AddDays(1);

        return db.DetailItems
            .AsNoTracking()
            .Where(d => d.Date >= dayStart && d.Date < nextDay)
            .Select(d => d.Amount)
            .AsEnumerable()
            .Sum();
    }

    public static decimal GetMonthTotal(DBContext db, int year, int month)
    {
        var monthStart = new DateTime(year, month, 1);
        var nextMonthStart = monthStart.AddMonths(1);

        return db.DetailItems
            .AsNoTracking()
            .Where(d => d.Date >= monthStart && d.Date < nextMonthStart)
            .Select(d => d.Amount)
            .AsEnumerable()
            .Sum();
    }

    public static decimal GetYearTotal(DBContext db, int year)
    {
        var yearStart = new DateTime(year, 1, 1);
        var nextYearStart = yearStart.AddYears(1);

        return db.DetailItems
            .AsNoTracking()
            .Where(d => d.Date >= yearStart && d.Date < nextYearStart)
            .Select(d => d.Amount)
            .AsEnumerable()
            .Sum();
    }
}
