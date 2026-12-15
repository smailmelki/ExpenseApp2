using System.Globalization;
using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Extensions;
using CommunityToolkit.Maui.Views;
using ExpenseApp.Models;
using ExpenseApp.Resources.languag;

namespace ExpenseApp.ItemsView;

public partial class AddCatPopup : Popup<TreeItem?>
{
    readonly TreeItem treeItem;

    public AddCatPopup(TreeItem treeItem)
    {
        InitializeComponent();
        this.treeItem = treeItem;
        if (treeItem.ID != 0)
        {
            lblTitle.Text = AppResource.lbl_ItemEdit;
            GetItem();
        }
        else
        {
            boxColor.Color = GetRandomColor();
        }

        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
            borderContainer.FlowDirection = FlowDirection.RightToLeft;
        else
            borderContainer.FlowDirection = FlowDirection.LeftToRight;
    }

    private void GetItem()
    {
        txtItemTitle.Text = treeItem.Title;
        string? hexColor = treeItem.color;
        if (string.IsNullOrEmpty(hexColor))
            hexColor = "#FFFFFF";
        boxColor.Color = Color.FromArgb(hexColor);
    }

    private static readonly Random _random = new Random();

    Color GetRandomColor()
    {
        byte red = (byte)_random.Next(256);
        byte green = (byte)_random.Next(256);
        byte blue = (byte)_random.Next(256);
        return Color.FromRgb(red, green, blue);
    }

    private bool SetItem()
    {
        if (string.IsNullOrEmpty(txtItemTitle.Text))
        {
            Toast.Make(AppResource.msg_error4, ToastDuration.Short, 14).Show();
            return false;
        }
        else
        {
            treeItem.Title = txtItemTitle.Text;
            treeItem.color = boxColor.Color.ToHex();
            return true;
        }
    }

    private async void btnSave_Clicked(object sender, EventArgs e)
    {
        if (SetItem())
            await CloseAsync(treeItem);
    }

    private async void btnCancel_Clicked(object sender, EventArgs e)
    {
        await CloseAsync(null);
    }

    private async void btnColor_Clicked(object sender, EventArgs e)
    {
        var currentPage = Application.Current?.Windows.FirstOrDefault()?.Page;
        if (currentPage == null)
            return;

        var popup = new ColorsPopup();
        var result = await currentPage.ShowPopupAsync<Color?>(popup);

        if (result.Result is Color selectedColor)
        {
            boxColor.Color = selectedColor;
        }
    }
}
