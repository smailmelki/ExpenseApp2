using System.Globalization;
using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using ExpenseApp.Classes;
using ExpenseApp.Models;
using ExpenseApp.Resources.languag;
using Microsoft.EntityFrameworkCore;

namespace ExpenseApp.ItemsView;

public partial class AddItemPopup : Popup<DetailItem?>
{
    private const int MaxNoteLength = 100;
    readonly DetailItem detailItem;
    readonly bool _isEditMode;
    private bool _isBusy;

    public AddItemPopup()
    {
        InitializeComponent();
        borderContainer.FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;

        LoadCategories();
        detailItem = new DetailItem();
        _isEditMode = false;
    }

    public AddItemPopup(DetailItem detail)
    {
        InitializeComponent();
        borderContainer.FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;

        btnAdd.Text = AppResource.btnSave;
        LoadCategories();
        detailItem = detail;
        _isEditMode = true;
        GetData();
    }

    private void LoadCategories()
    {
        using var db = new DBContext();
        var categories = db.TreeItems.AsNoTracking().OrderBy(t => t.ID).ToList();
        PkrCat.ItemsSource = categories;
        if (categories.Count == 0)
        {
            btnAdd.IsEnabled = false;
        }
    }

    private async void btnAdd_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            if (await IsDataValid())
            {
                SetData();
                await CloseAsync(detailItem);
            }
        }
        finally
        {
            _isBusy = false;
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
        if (!string.IsNullOrWhiteSpace(TxtNote.Text) && TxtNote.Text.Trim().Length > MaxNoteLength)
        {
            bool isArabic = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar", StringComparison.OrdinalIgnoreCase);
            string msg = isArabic
                ? $"الملاحظة يجب ألا تتجاوز {MaxNoteLength} حرفاً."
                : $"Note must be {MaxNoteLength} characters or fewer.";
            await Toast.Make(msg, ToastDuration.Short, 14).Show();
            return false;
        }
        return true;
    }

    private async void btnCancel_Clicked(object sender, EventArgs e)
    {
        await CloseAsync(null);
    }
}
