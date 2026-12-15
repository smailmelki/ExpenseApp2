using CommunityToolkit.Maui.Extensions;
using CommunityToolkit.Maui.Views;
using ExpenseApp.Models;
using ExpenseApp.Resources.languag;
using System.Globalization;

namespace ExpenseApp.ItemsView;

public partial class CatigoryPage : ContentPage
{
    public CatigoryPage()
	{
		InitializeComponent();
        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
            FlowDirection = FlowDirection.RightToLeft;
        else
            FlowDirection = FlowDirection.LeftToRight;
        LoadCategories();
    }

    private void LoadCategories()
    {
        using var db = new DBContext();
        collectionItem.ItemsSource = db.TreeItems.ToList();
    }

    private async void btnAddItem_Clicked(object sender, EventArgs e)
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

    private async void btnEdit_Clicked(object sender, EventArgs e)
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

    private async void btnDelete_Clicked(object sender, EventArgs e)
    {
        if ((sender as ImageButton)?.BindingContext is TreeItem item)
        {
            bool answer = await DisplayAlertAsync(AppResource.lblDelete, AppResource.lblDeleteMsg, AppResource.lblYes, AppResource.lblNo);
            if (answer)
            {
                using var db = new DBContext();
                var entity = db.TreeItems.Find(item.ID);
                if (entity != null)
                {
                    db.TreeItems.Remove(entity);
                    db.SaveChanges();
                }
                LoadCategories();
            }
        }
    }
}