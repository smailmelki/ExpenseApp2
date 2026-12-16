using ExpenseApp.Classes;
using ExpenseApp.ItemsView;
using ExpenseApp.Models;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;

namespace ExpenseApp.Pages;

public partial class StatePage : ContentPage
{
    public ObservableCollection<TreeItem> Items { get; set; } = new ObservableCollection<TreeItem>();
    private CultureInfo _culture = CultureManeger.GetCultureInfo(Tools.MyCultureInfo);
    private bool _isBusy;
    private bool _isInitializingPicker;

    public StatePage()
    {
        InitializeComponent();
        FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _culture = CultureManeger.GetCultureInfo(Tools.MyCultureInfo);
        FillPicker();
        if (pkrYear.SelectedItem != null && int.TryParse(pkrYear.SelectedItem.ToString(), out int selectedYear))
        {
            FillData(selectedYear);
        }
    }

    private void FillPicker()
    {
        _isInitializingPicker = true;
        try
        {
            string? previousSelection = pkrYear.SelectedItem?.ToString();
            using var db = new DBContext();
            var years = ExpenseSummaryLogic.GetAvailableYears(db).Select(y => y.ToString()).ToList();
            pkrYear.ItemsSource = years;

            string targetYear = previousSelection != null && years.Contains(previousSelection)
                ? previousSelection
                : DateTime.Now.Year.ToString();

            int index = years.IndexOf(targetYear);
            pkrYear.SelectedIndex = index >= 0 ? index : 0;
        }
        finally
        {
            _isInitializingPicker = false;
        }
    }

    private void FillData(int year)
    {
        using var db = new DBContext();
        var yearStart = new DateTime(year, 1, 1);
        var nextYearStart = yearStart.AddYears(1);

        var detailItems = db.DetailItems
            .AsNoTracking()
            .Where(d => d.Date >= yearStart && d.Date < nextYearStart)
            .ToList();
        var treeItems = db.TreeItems.AsNoTracking().ToList();
        var categoryDict = treeItems.ToDictionary(t => t.ID, t => t);

        decimal yearTotal = detailItems.Sum(d => d.Amount);
        lblYear.Text = yearTotal.ToString("C", _culture);

        var data = detailItems
            .GroupBy(d => new { d.Date.Year, d.Date.Month })
            .OrderByDescending(g => g.Key.Month)
            .Select(g => new MonthlySummary
            {
                MonthName = new DateTime(g.Key.Year, g.Key.Month, 1).ToString("MMMM", _culture),
                YearName = g.Key.Year.ToString(),
                TotalAmount = g.Sum(d => d.Amount).ToString("C", _culture),
                IsExpanded = false,
                SupDetails = g.OrderByDescending(d => d.Date).Select(d =>
                {
                    categoryDict.TryGetValue(d.ParentID, out var cat);
                    return new catTree
                    {
                        Title = cat?.Title ?? "—",
                        Cost = d.Amount,
                        Note = d.Note,
                        date = d.Date
                    };
                }).ToList(),
                Details = g.GroupBy(d => d.ParentID).Select(g2 =>
                {
                    categoryDict.TryGetValue(g2.Key, out var cat);
                    decimal catSum = g2.Sum(item => item.Amount);
                    return new catTree
                    {
                        Title = cat?.Title ?? "—",
                        color = cat?.color ?? "#808080",
                        Cost = catSum,
                        Amount = catSum.ToString("C", _culture)
                    };
                }).OrderByDescending(c => c.Cost).ToList()
            }).ToList();

        CollectionItemView.ItemsSource = data;
    }

    private void pkrYear_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (_isInitializingPicker || pkrYear.SelectedItem == null)
            return;

        if (int.TryParse(pkrYear.SelectedItem.ToString(), out int year))
        {
            FillData(year);
        }
    }

    private async void Button_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        if ((sender as Button)?.BindingContext is not MonthlySummary item)
            return;

        _isBusy = true;
        try
        {
            await Navigation.PushAsync(new ItemDetailsPage(item));
        }
        finally
        {
            _isBusy = false;
        }
    }
}

public class MonthlySummary
{
    public string? MonthName { get; set; }
    public string? YearName { get; set; }
    public string? TotalAmount { get; set; }
    public bool IsExpanded { get; set; }
    public List<catTree>? Details { get; set; }
    public List<catTree>? SupDetails { get; set; }
}

public class catTree
{
    public string? Title { get; set; }
    public string? Amount { get; set; }
    public decimal Cost { get; set; }
    public string? color { get; set; }
    public string? Note { get; set; }
    public DateTime date { get; set; }
}
