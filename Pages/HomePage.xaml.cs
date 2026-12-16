using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Core.Extensions;
using CommunityToolkit.Maui.Extensions;
using CommunityToolkit.Maui.Views;
using ExpenseApp.Classes;
using ExpenseApp.ItemsView;
using ExpenseApp.Models;
using ExpenseApp.Resources.languag;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;

namespace ExpenseApp.Pages;

public partial class HomePage : ContentPage
{
    private CultureInfo _culture = CultureManeger.GetCultureInfo(Tools.MyCultureInfo);
    private decimal _sumMonth;
    private decimal _sumDay;
    private bool _isBusy;

    public string CurrentDate => DateTime.Now.ToString("MMMM yyyy", _culture);

    ObservableCollection<ExpensView> items = new ObservableCollection<ExpensView>();

    public HomePage()
    {
        InitializeComponent();
        BindingContext = this;
        FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _culture = CultureManeger.GetCultureInfo(Tools.MyCultureInfo);
        lblname.Text = Tools.Name;
        OnPropertyChanged(nameof(CurrentDate));
        GetData();
    }

    void GetData()
    {
        using var db = new DBContext();
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);

        var todayRows = (from d in db.DetailItems.AsNoTracking()
                         where d.Date >= today && d.Date < tomorrow
                         join t in db.TreeItems.AsNoTracking() on d.ParentID equals t.ID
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
            Title = string.IsNullOrWhiteSpace(r.Note) ? r.CategoryTitle : $"{r.CategoryTitle} ({r.Note})",
            Date = r.Date.ToString("dd MMMM, HH:mm", _culture),
            Amount = r.Amount.ToString("C", _culture),
        }).ToObservableCollection();

        itemCollection.ItemsSource = items;

        _sumDay = todayRows.Sum(r => r.Amount);
        AmountDay.Text = _sumDay.ToString("C", _culture);

        _sumMonth = ExpenseSummaryLogic.GetMonthTotal(db, today.Year, today.Month);
        AmountMonth.Text = _sumMonth.ToString("C", _culture);

        decimal budget = AmountHelper.ParseBudget(Tools.Amount);
        brdrMonth.Stroke = (budget > 0m && _sumMonth > budget) ? Colors.OrangeRed : Colors.Gray;
    }

    private async void btnAddItem_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        _isBusy = true;
        try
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
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private static bool TryExtractCommandId(object sender, out int id)
    {
        id = 0;
        object? param = sender switch
        {
            SwipeItem swipeItem => swipeItem.CommandParameter,
            ImageButton imageButton => imageButton.CommandParameter,
            _ => null
        };

        return param != null && int.TryParse(param.ToString(), out id);
    }

    private async void Menu_Delete_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        if (!TryExtractCommandId(sender, out int id))
            return;

        _isBusy = true;
        try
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

            if (!confirmDelete)
                return;

            DetailItem? itemToDelete;
            using (var db = new DBContext())
            {
                itemToDelete = db.DetailItems.Find(selectedItem.ID);
            }

            if (itemToDelete == null)
                return;

            decimal amount = itemToDelete.Amount;
            var selectedIndex = items.IndexOf(selectedItem);
            items.Remove(selectedItem);
            itemCollection.IsEnabled = false;
            btnAddItem.IsEnabled = false;

            _sumDay -= amount;
            _sumMonth -= amount;
            AmountDay.Text = _sumDay.ToString("C", _culture);
            AmountMonth.Text = _sumMonth.ToString("C", _culture);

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
                _sumDay += amount;
                _sumMonth += amount;
                AmountDay.Text = _sumDay.ToString("C", _culture);
                AmountMonth.Text = _sumMonth.ToString("C", _culture);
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
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
            GetData();
        }
        finally
        {
            itemCollection.IsEnabled = true;
            btnAddItem.IsEnabled = true;
            _isBusy = false;
        }
    }

    private async void Menu_Edit_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        if (!TryExtractCommandId(sender, out int id))
            return;

        _isBusy = true;
        try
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
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
        }
        finally
        {
            _isBusy = false;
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
