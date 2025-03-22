using System.Globalization;
using ExpenseApp.Classes;
using ExpenseApp.Pages;
using ExpenseApp.Resources.languag;

namespace ExpenseApp.ItemsView;

public partial class ItemDetailsPage : ContentPage
{
    private readonly ChartBareClass? _drawable;
    private readonly CultureInfo culture = CultureManeger.GetCultureInfo(Tools.MyCultureInfo);

    public ItemDetailsPage(MonthlySummary data)
    {
        InitializeComponent();
        // ÷»ÿ « Ã«Â «·‰’ »‰«¡ ⁄·Ï «··€…
        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
        {
            CollectionDetails.FlowDirection=FlowDirection.RightToLeft;
            gridDetails.FlowDirection = FlowDirection.RightToLeft;
        }
        else
        {
            CollectionDetails.FlowDirection=FlowDirection.LeftToRight;
            gridDetails.FlowDirection = FlowDirection.LeftToRight;
        }       

        if (data.Details?.Any() == true)
            _drawable = new ChartBareClass(data.Details);

        BindingContext = new { GridDrawable = _drawable };
        lblMonth.Text = $"{data.MonthName} {data.YearName}";

        //  Ã„Ì⁄ «·»Ì«‰«  Õ”» «· «—ÌŒ ÊÕ”«» „Ã„Ê⁄ Amount
        if (data.SupDetails?.Any() != true)
            return;

        var groupedData = data.SupDetails
            .Where(c => c.Cost != 0) // «” »⁄«œ «·ﬁÌ„ «·›«—€…
            .GroupBy(c => c.date.ToString("dd MMMM", culture))
            .Select(g => new ShowDate
            {
                date = g.Key.ToString(),
                Total = g.Sum(c => c.Cost).ToString("C", culture),
                Details = g.Select(c => new dateDetails
                {
                    Amount = c.Cost.ToString("C", culture),
                    Title = c.Title,
                    Note = c.Note,
                    Time = c.date.ToString("HH:mm")
                }).ToList()
            });

        CollectionDetails.ItemsSource = groupedData;
        lblTotal.Text = $"{AppResource.lblStatisTotal} {data.TotalAmount}";
    }
}

class ShowDate
{
    public string? date { get; set; }
    public string? Total { get; set; }
    public List<dateDetails>? Details { get; set; } //  ›«’Ì· «·”ÿ—
}

class dateDetails
{
    public string? Amount { get; set; }
    public string? Title { get; set; }
    public string? Note { get; set; }
    public string? Time { get; set; }
}
