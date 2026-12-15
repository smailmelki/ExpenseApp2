using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Core.Extensions;
using CommunityToolkit.Maui.Extensions;
using CommunityToolkit.Maui.Views;
using ExpenseApp.Classes;
using ExpenseApp.ItemsView;
using ExpenseApp.Models;
using ExpenseApp.Resources.languag;
using System.Collections.ObjectModel;
using System.Globalization;

namespace ExpenseApp.Pages;

public partial class HomePage : ContentPage
{
    readonly CultureInfo culture = CultureManeger.GetCultureInfo(Tools.MyCultureInfo);
    decimal SumMonth;
    decimal SumDay;

    public string CurrentDate => DateTime.Now.ToString("MMMM yyyy", culture);

    ObservableCollection<ExpensView> items = new ObservableCollection<ExpensView>();

    public HomePage()
    {
        InitializeComponent();
        BindingContext = this;
        lblname.Text = Tools.Name;
        GetData();
        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
            FlowDirection = FlowDirection.RightToLeft;
        else
            FlowDirection = FlowDirection.LeftToRight;
    }

    void GetData()
    {
        using var db = new DBContext();
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var nextMonthStart = monthStart.AddMonths(1);

        var todayRows = (from d in db.DetailItems
                         where d.Date >= today && d.Date < tomorrow
                         join t in db.TreeItems on d.ParentID equals t.ID
                         orderby d.Date descending
                         select new
                         {
                             d.ID,
                             d.ParentID,
                             CategoryTitle = t.Title,
                             d.Note,
                             d.Date,
                             d.Amount
                         }).ToList();

        items = todayRows.Select(r => new ExpensView
        {
            ID = r.ID,
            ParentID = r.ParentID,
            Title = r.CategoryTitle + " (" + r.Note + ")",
            Date = r.Date.ToString("dd MMMM, HH:mm", culture),
            Amount = r.Amount.ToString("C", culture),
        }).ToObservableCollection();

        itemCollection.ItemsSource = items;

        SumDay = todayRows.Sum(r => r.Amount);
        AmountDay.Text = SumDay.ToString("C", culture);

        SumMonth = db.DetailItems
            .Where(d => d.Date >= monthStart && d.Date < nextMonthStart)
            .Select(d => d.Amount)
            .AsEnumerable()
            .Sum();

        AmountMonth.Text = SumMonth.ToString("C", culture);

        decimal budget = AmountHelper.ParseBudget(Tools.Amount);
        brdrMonth.Stroke = (budget > 0m && SumMonth > budget) ? Colors.OrangeRed : Colors.Gray;
    }

    private async void btnAddItem_Clicked(object sender, EventArgs e)
    {
        var popup = new AddItemPopup();
        var result = await this.ShowPopupAsync<DetailItem?>(popup);
        if (result.Result is DetailItem detail)
        {
            using var db = new DBContext();
            db.DetailItems.Add(detail);
            db.SaveChanges();
            GetData();
        }
    }

    private async void Menu_Delete_Clicked(object sender, EventArgs e)
    {
        var swipeItem = sender as SwipeItem;
        if (swipeItem != null &&
            swipeItem.CommandParameter != null &&
            int.TryParse(swipeItem.CommandParameter.ToString(), out int id))
        {
            var selectedItem = items.FirstOrDefault(i => i.ID == id);
            if (selectedItem == null)
            {
                await DisplayAlertAsync("Error", "Item not found", "OK");
                return;
            }

            bool confirmDelete = await DisplayAlertAsync(
                AppResource.lblDelete,
                $"{AppResource.lblDeleteMsg} {selectedItem.Title}?",
                AppResource.lblYes,
                AppResource.lblNo
            );

            if (confirmDelete)
            {
                DetailItem? itemToDelete;
                using (var db = new DBContext())
                {
                    itemToDelete = db.DetailItems.Find(selectedItem.ID);
                }

                if (itemToDelete != null)
                {
                    decimal amount = itemToDelete.Amount;
                    var selectedIndex = items.IndexOf(selectedItem);
                    items.Remove(selectedItem);
                    itemCollection.IsEnabled = false;
                    btnAddItem.IsEnabled = false;

                    SumDay -= amount;
                    SumMonth -= amount;
                    AmountDay.Text = SumDay.ToString("C", culture);
                    AmountMonth.Text = SumMonth.ToString("C", culture);

                    bool backDelete = false;
                    var snackbarOptions = new SnackbarOptions
                    {
                        BackgroundColor = Colors.DarkGray,
                        TextColor = Colors.White,
                        ActionButtonTextColor = Colors.Yellow,
                        CornerRadius = new CornerRadius(10)
                    };
                    var tcs = new TaskCompletionSource<bool>();

                    var snackbar = Snackbar.Make(
                        AppResource.lblDeleteSecces,
                        action: () =>
                        {
                            backDelete = true;
                            tcs.TrySetResult(true);
                        },
                        actionButtonText: AppResource.btnBack,
                        duration: TimeSpan.FromSeconds(5),
                        visualOptions: snackbarOptions
                    );

                    await snackbar.Show();
                    await Task.WhenAny(tcs.Task, Task.Delay(5000));

                    if (backDelete)
                    {
                        items.Insert(selectedIndex, selectedItem);
                        await Toast.Make(
                            AppResource.lblDeleteBack,
                            duration: ToastDuration.Short,
                            textSize: 14
                        ).Show();
                        SumDay += amount;
                        SumMonth += amount;
                        AmountDay.Text = SumDay.ToString("C", culture);
                        AmountMonth.Text = SumMonth.ToString("C", culture);
                    }
                    else
                    {
                        using var db = new DBContext();
                        var entity = db.DetailItems.Find(itemToDelete.ID);
                        if (entity != null)
                        {
                            db.DetailItems.Remove(entity);
                            db.SaveChanges();
                        }
                        GetData();
                    }

                    itemCollection.IsEnabled = true;
                    btnAddItem.IsEnabled = true;
                }
            }
        }
    }

    private async void Menu_Edit_Clicked(object sender, EventArgs e)
    {
        var swipeItem = sender as SwipeItem;
        if (swipeItem != null &&
            swipeItem.CommandParameter != null &&
            int.TryParse(swipeItem.CommandParameter.ToString(), out int id))
        {
            var selectedItem = items.FirstOrDefault(i => i.ID == id);
            if (selectedItem == null)
            {
                await DisplayAlertAsync("Error", "Item not found", "OK");
                return;
            }

            DetailItem? itemToEdit;
            using (var db = new DBContext())
            {
                itemToEdit = db.DetailItems.Find(selectedItem.ID);
            }

            if (itemToEdit != null)
            {
                var popup = new AddItemPopup(itemToEdit);
                var result = await this.ShowPopupAsync<DetailItem?>(popup);
                if (result.Result is DetailItem updatedItem)
                {
                    using var db = new DBContext();
                    db.DetailItems.Update(updatedItem);
                    db.SaveChanges();
                    GetData();
                }
            }
        }
    }
}

public class ExpensView
{
    public int ID { get; set; }
    public int ParentID { get; set; }
    public string Title { get; set; } = "";
    public string? Date { get; set; }
    public string Amount { get; set; } = "0";
}
