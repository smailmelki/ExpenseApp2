using ExpenseApp.Classes;
using ExpenseApp.ItemsView;
using ExpenseApp.Models;
using System.Collections.ObjectModel;
using System.Globalization;

namespace ExpenseApp.Pages;

public partial class StatePage : ContentPage
{
    public ObservableCollection<TreeItem> Items { get; set; } = new ObservableCollection<TreeItem>();
    readonly CultureInfo culture = CultureManeger.GetCultureInfo(Tools.MyCultureInfo);

    public StatePage()
    {
        InitializeComponent();
        FillPicker();
        FillData(Convert.ToInt32(pkrYear.SelectedItem));
        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
            FlowDirection = FlowDirection.RightToLeft;
        else
            FlowDirection = FlowDirection.LeftToRight;
    }

    private void FillPicker()
    {
        pkrYear.ItemsSource = Enumerable.Range(2024, 7).Select(year => year.ToString()).ToList();
        int index = pkrYear.ItemsSource.IndexOf(DateTime.Now.Date.Year.ToString());
        if (index == -1)
            index = 0;
        pkrYear.SelectedIndex = index;
    }

    private void FillData(int year)
    {
        using var db = new DBContext();
        var yearStart = new DateTime(year, 1, 1);
        var nextYearStart = yearStart.AddYears(1);

        var detailItems = db.DetailItems
            .Where(d => d.Date >= yearStart && d.Date < nextYearStart)
            .ToList();
        var treeItems = db.TreeItems.ToList();
        var categoryDict = treeItems.ToDictionary(t => t.ID, t => t);

        var data = detailItems
            .GroupBy(d => new { d.Date.Year, d.Date.Month })
            .Select(g => new MonthlySummary
            {
                MonthName = new DateTime(g.Key.Year, g.Key.Month, 1).ToString("MMMM", culture),
                YearName = g.Key.Year.ToString(),
                TotalAmount = g.Sum(d => d.Amount).ToString("C", culture),
                IsExpanded = false,
                SupDetails = g.Select(d =>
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
                        Amount = catSum.ToString("C", culture)
                    };
                }).ToList()
            }).ToList();

        CollectionItemView.ItemsSource = data;
    }

    private void pkrYear_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (pkrYear.SelectedItem == null)
            return;

        int year = Convert.ToInt32(pkrYear.SelectedItem);
        var yearStart = new DateTime(year, 1, 1);
        var nextYearStart = yearStart.AddYears(1);

        using var db = new DBContext();
        decimal yearTotal = db.DetailItems
            .Where(b => b.Date >= yearStart && b.Date < nextYearStart)
            .Select(s => s.Amount)
            .AsEnumerable()
            .Sum();

        lblYear.Text = yearTotal.ToString("C", culture);
        FillData(year);
    }

    private async void Button_Clicked(object sender, EventArgs e)
    {
        MonthlySummary item = (MonthlySummary)((Button)sender).BindingContext;
        await Navigation.PushAsync(new ItemDetailsPage(item));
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
