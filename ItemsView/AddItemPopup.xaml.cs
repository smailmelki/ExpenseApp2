using System.Globalization;
using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using ExpenseApp.Classes;
using ExpenseApp.Models;
using ExpenseApp.Resources.languag;

namespace ExpenseApp.ItemsView;

public partial class AddItemPopup : Popup<DetailItem?>
{
    readonly DetailItem detailItem;
    readonly bool _isEditMode;

    public AddItemPopup()
    {
        InitializeComponent();
        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
            borderContainer.FlowDirection = FlowDirection.RightToLeft;
        else
            borderContainer.FlowDirection = FlowDirection.LeftToRight;

        LoadCategories();
        detailItem = new DetailItem();
        _isEditMode = false;
    }

    public AddItemPopup(DetailItem detail)
    {
        InitializeComponent();
        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
            borderContainer.FlowDirection = FlowDirection.RightToLeft;
        else
            borderContainer.FlowDirection = FlowDirection.LeftToRight;

        btnAdd.Text = AppResource.btnSave;
        LoadCategories();
        detailItem = detail;
        _isEditMode = true;
        GetData();
    }

    private void LoadCategories()
    {
        using var db = new DBContext();
        PkrCat.ItemsSource = db.TreeItems.ToList();
    }

    private async void btnAdd_Clicked(object sender, EventArgs e)
    {
        if (await IsDataValid())
        {
            SetData();
            await CloseAsync(detailItem);
        }
    }

    void SetData()
    {
        if (PkrCat.SelectedItem is not TreeItem selectedCategory)
            return;

        if (!AmountHelper.TryParseAmount(TxtAmount.Text, out decimal parsedAmount))
            return;

        ExpenseEditorLogic.ApplyExpenseChanges(
            detailItem,
            selectedCategory.ID,
            parsedAmount,
            TxtNote.Text,
            _isEditMode,
            AppResource.lbl_NoDetails);
    }

    void GetData()
    {
        if (PkrCat.ItemsSource is List<TreeItem> categories)
        {
            PkrCat.SelectedItem = categories.FirstOrDefault(c => c.ID == detailItem.ParentID);
        }
        TxtAmount.Text = AmountHelper.FormatInputAmount(detailItem.Amount);
        TxtNote.Text = detailItem.Note;
    }

    private async Task<bool> IsDataValid()
    {
        if (PkrCat.SelectedItem == null)
        {
            await Toast.Make(AppResource.msg_error1, ToastDuration.Short, 14).Show();
            return false;
        }
        if (string.IsNullOrWhiteSpace(TxtAmount.Text))
        {
            await Toast.Make(AppResource.msg_error2, ToastDuration.Short, 14).Show();
            return false;
        }
        if (!AmountHelper.TryParseAmount(TxtAmount.Text, out _))
        {
            await Toast.Make(AppResource.msg_error3, ToastDuration.Short, 14).Show();
            return false;
        }
        if (!string.IsNullOrWhiteSpace(TxtNote.Text) && TxtNote.Text.Length > 12)
        {
            await Toast.Make(AppResource.msg_Text_Length, ToastDuration.Short, 14).Show();
            return false;
        }
        return true;
    }

    private async void btnCancel_Clicked(object sender, EventArgs e)
    {
        await CloseAsync(null);
    }
}
