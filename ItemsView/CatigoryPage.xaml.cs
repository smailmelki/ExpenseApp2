using CommunityToolkit.Maui.Extensions;
using CommunityToolkit.Maui.Views;
using ExpenseApp.Classes;
using ExpenseApp.Models;
using ExpenseApp.Resources.languag;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace ExpenseApp.ItemsView;

public partial class CatigoryPage : ContentPage
{
    private bool _isBusy;

    public CatigoryPage()
    {
        InitializeComponent();
        FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;
        LoadCategories();
    }

    private void LoadCategories()
    {
        using var db = new DBContext();
        collectionItem.ItemsSource = db.TreeItems.AsNoTracking().OrderBy(t => t.ID).ToList();
    }

    private async void btnAddItem_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            var popup = new AddCatPopup(new TreeItem());
            var result = await this.ShowPopupAsync<TreeItem?>(popup);

            if (result.Result is TreeItem newItem)
            {
                using var db = new DBContext();
                db.TreeItems.Add(newItem);
                db.SaveChanges();
                LoadCategories();
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async void btnEdit_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            TreeItem? item = (sender as ImageButton)?.BindingContext as TreeItem;
            if (item != null)
            {
                var popup = new AddCatPopup(item);
                var result = await this.ShowPopupAsync<TreeItem?>(popup);

                if (result.Result is TreeItem updatedItem)
                {
                    using var db = new DBContext();
                    db.TreeItems.Update(updatedItem);
                    db.SaveChanges();
                    LoadCategories();
                }
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async void btnDelete_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            if ((sender as ImageButton)?.BindingContext is TreeItem item)
            {
                bool isArabic = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar", StringComparison.OrdinalIgnoreCase);

                using (var db = new DBContext())
                {
                    int linkedCount = CategoryLogic.GetLinkedExpenseCount(db, item.ID);
                    if (linkedCount > 0)
                    {
                        string title = isArabic ? "لا يمكن حذف التصنيف" : "Cannot Delete Category";
                        string msg = isArabic
                            ? $"لا يمكن حذف التصنيف \"{item.Title}\" لوجود {linkedCount} مصروف مرتبط به. يرجى تعديل أو حذف المصروفات المرتبطة أولاً."
                            : $"Category \"{item.Title}\" cannot be deleted because it has {linkedCount} linked expense(s). Please reassign or delete those expenses first.";
                        await DisplayAlertAsync(title, msg, "OK");
                        return;
                    }
                }

                bool answer = await DisplayAlertAsync(
                    AppResource.lblDelete,
                    $"{AppResource.lblDeleteMsg} \"{item.Title}\"؟",
                    AppResource.lblYes,
                    AppResource.lblNo);

                if (answer)
                {
                    using var db = new DBContext();
                    var deleteResult = CategoryLogic.TryDeleteCategory(db, item.ID);
                    if (!deleteResult.Success)
                    {
                        string title = isArabic ? "لا يمكن حذف التصنيف" : "Cannot Delete Category";
                        await DisplayAlertAsync(title, deleteResult.ErrorMessage ?? "Delete failed.", "OK");
                        return;
                    }
                    LoadCategories();
                }
            }
        }
        finally
        {
            _isBusy = false;
        }
    }
}