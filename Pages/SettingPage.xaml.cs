using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;
using ExpenseApp.Classes;
using ExpenseApp.ItemsView;
using ExpenseApp.Models;
using ExpenseApp.ParsonalTools;
using ExpenseApp.Resources.languag;
using Microsoft.EntityFrameworkCore;
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;

namespace ExpenseApp.Pages;

public partial class SettingPage : ContentPage
{
    CultureManeger cultureManeger = new CultureManeger();
    string NotifyTime = "3";
    int _tapCount;
    bool _isBusy;
    private readonly INotificationService _notificationService;
    public SettingPage(INotificationService notificationService)
	{
		InitializeComponent();
        _notificationService = notificationService;
        CurrencyPicker.ItemsSource = cultureManeger.currencies;
        GetDefault();
        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
            FlowDirection = FlowDirection.RightToLeft;
        else
            FlowDirection = FlowDirection.LeftToRight;
    }
    private void GetDefault()
    {
        try
        {
            btnAr.BackgroundColor = Tools.Long == "ar" ? Colors.Orange : Colors.Transparent;
            btnEn.BackgroundColor = Tools.Long == "en" ? Colors.Orange : Colors.Transparent;
            SwMode.IsToggled = Tools.Mode == "Dark";
            txtName.Text = Tools.Name;
            txtAmount.Text = Tools.Amount;
            CurrencyPicker.SelectedIndex = CurrencyPicker.ItemsSource.Cast<Currency>().ToList().FindIndex(c => c.Culture == Tools.MyCultureInfo);
            SwNotify.IsToggled = Tools.Notify;
            lblCaruncy2.Text = Tools.currency;
            NotifyTime = string.IsNullOrWhiteSpace(Tools.NotifyTime) ? "3" : Tools.NotifyTime;
            btn3.IsEnabled = btn6.IsEnabled = btn12.IsEnabled = SwNotify.IsToggled;
            lblVersion.Text = $"v{AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})";

            btn3.TextColor = NotifyTime == btn3.tag ? Colors.Black : Colors.White;
            btn6.TextColor = NotifyTime == btn6.tag ? Colors.Black : Colors.White;
            btn12.TextColor = NotifyTime == btn12.tag ? Colors.Black : Colors.White;

            btn3.BackgroundColor = NotifyTime == btn3.tag ? Colors.White : Colors.Gray;
            btn6.BackgroundColor = NotifyTime == btn6.tag ? Colors.White : Colors.Gray;
            btn12.BackgroundColor = NotifyTime == btn12.tag ? Colors.White : Colors.Gray;

        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }
    }

    // معالج حدث اختيار العملة
    private void OnCurrencySelected(object sender, EventArgs e)
    {
        var selectedCurrency = (Currency)CurrencyPicker.SelectedItem;
        if (selectedCurrency != null)
            lblCaruncy.Text = selectedCurrency.Symbol;
    }

    private async void btnItems_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            await Navigation.PushAsync(new CatigoryPage());
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void SwitchMode_Toggled(object sender, ToggledEventArgs e)
    {
        if (e.Value)
        {
            Tools.Mode = "Dark";
            if (Application.Current != null)
                Application.Current.UserAppTheme = AppTheme.Dark;
        }
        else
        {
            Tools.Mode = "Light";
            if (Application.Current != null)
                Application.Current.UserAppTheme = AppTheme.Light;
        }
        Tools.SaveMode();
    }
    /// <summary>
    /// حفظ اسم المستخدم
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private async void btnName_Clicked(object sender, EventArgs e)
    {
        Tools.Name = txtName.Text;
        Tools.SaveName();
        await Toast.Make(AppResource.msg_Saved, ToastDuration.Short, 14).Show();
    }
    /// <summary>
    /// حفظ العملة ورصيد المحفضة
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private async void btnAmount_ClickedAsync(object sender, EventArgs e)
    {
        if (!AmountHelper.TryParseAmount(txtAmount.Text, out decimal parsedBudget, allowZero: true))
        {
            await Toast.Make(AppResource.msg_error3, ToastDuration.Short, 14).Show();
            return;
        }

        Tools.Amount = AmountHelper.FormatInputAmount(parsedBudget);
        if (CurrencyPicker.SelectedItem is Currency currency)
        {
            Tools.currency = currency.Symbol ?? "د.ج";
            Tools.MyCultureInfo = currency.Culture ?? "ar-DZ";
            lblCaruncy2.Text = Tools.currency;
        }
        Tools.SaveAmount();
        await Toast.Make(AppResource.msg_Saved, ToastDuration.Short, 14).Show();
    }

    /// <summary>
    /// إنشاء نسخة احتياطية من قاعدة البيانات
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private async void btnBackUp_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            string? backupFolder = await SqliteBackupManager.PickBackupFolderAsync();
            if (string.IsNullOrEmpty(backupFolder))
            {
                await Toast.Make(AppResource.msg_BackUp1).Show();
                return;
            }

            string backupPath = SqliteBackupManager.GetUniqueBackupFilePath(backupFolder);
            string databasePath = DatabasePathHelper.GetDatabasePath();
            string schemaVersion;
            using (var context = new DBContext())
            {
                schemaVersion = DatabaseInitializer.GetCurrentSchemaVersion(context);
            }

            var result = await SqliteBackupManager.CreateBackupAsync(
                databasePath,
                backupPath,
                AppInfo.Current.VersionString,
                schemaVersion);

            if (result.Success)
                await DisplayAlertAsync(AppResource.msg_BackUp2, Path.GetFileName(result.FilePath ?? backupPath), "OK");
            else
                await DisplayAlertAsync(AppResource.Msg_BackUp3, result.Message, "OK");
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// استعادة قاعدة بيانات من نسخة احتياطية
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private async void btnRestor_Clicked(object sender, EventArgs e)
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            var backupPath = await SqliteBackupManager.PickBackupFileAsync();
            if (string.IsNullOrEmpty(backupPath))
            {
                await Toast.Make(AppResource.msg_Restor1).Show();
                return;
            }

            bool isArabic = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar", StringComparison.OrdinalIgnoreCase);
            bool confirm = await DisplayAlertAsync(
                isArabic ? "تأكيد الاستعادة" : "Confirm Restore",
                isArabic
                    ? "سيتم استبدال قاعدة البيانات الحالية بالنسخة المختارة (مع أخذ نسخة أمان تلقائية قبل الاستبدال). هل تريد المتابعة؟"
                    : "The current database will be replaced by the selected backup (an automatic safety backup will be created first). Continue?",
                AppResource.lblYes,
                AppResource.lblNo);

            if (!confirm)
                return;

            string databasePath = DatabasePathHelper.GetDatabasePath();
            var result = await SqliteBackupManager.RestoreBackupAsync(backupPath, databasePath);
            if (result.Success)
            {
                await Toast.Make(AppResource.msg_Restor2).Show();
                var app = Application.Current;
                var window = app?.Windows.FirstOrDefault();

                if (window != null)
                {
                    window.Page = new AppShell();
}
            }
            else
            {
                await DisplayAlertAsync(AppResource.msg_Restore3, result.Message, "OK");
            }
        }
        catch
        {
            await Toast.Make(AppResource.msg_Restor5).Show();
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// يولد اسم ملف نسخة احتياطية جديدة بناءً على التاريخ والوقت الحاليين.
    /// </summary>
    /// <returns>اسم ملف النسخة الاحتياطية</returns>
    private static string GenerateBackupFileName()
    {
        return $"backup_Exp_{DateTime.Now:yyyyMMdd_HHmmss}.db";
    }

    /// <summary>
    /// التحويل الى اللغة العربية
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void btnAr_Clicked(object sender, EventArgs e)
    {
        btnAr.BackgroundColor = Colors.Orange;
        btnEn.BackgroundColor = Colors.Transparent;
        Tools.Long = "ar";
        Tools.SaveLong();
        CultureManeger.ChangeLanguage(Tools.Long);
    }

    /// <summary>
    /// التحويل الى اللغة الانجليزية
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void btnEn_Clicked(object sender, EventArgs e)
    {
        btnEn.BackgroundColor = Colors.Orange;
        btnAr.BackgroundColor = Colors.Transparent;
        Tools.Long = "en";
        Tools.SaveLong();
        CultureManeger.ChangeLanguage(Tools.Long);
    }   

    /// <summary>
    /// تفعيل الاشعارات
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void SwNotify_Toggled(object sender, ToggledEventArgs e)
    {
        btn3.IsEnabled = btn6.IsEnabled = btn12.IsEnabled = SwNotify.IsToggled;
    }
    /// <summary>
    /// تحديد وقت الاشعارات
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Button_Clicked(object sender, EventArgs e)
    {
        btn3.BackgroundColor =
        btn6.BackgroundColor =
        btn12.BackgroundColor =
        Colors.Gray;

        btn3.TextColor =
        btn6.TextColor =
        btn12.TextColor =
        Colors.White;

        var btn = sender as MyButton;
        if (btn != null)
        {
            btn.BackgroundColor = Color.FromArgb("#FFFFFF");
            btn.TextColor = Colors.Black;
            NotifyTime = btn.tag;
        }
    }
    /// <summary>
    /// حغظ اعدادات الاشعار
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private async void btnNotify_ClickedAsync(object sender, EventArgs e)
    {
        // التحقق من اختيار وقت التنبيه إذا كان التبديل مفعلاً
        if (SwNotify.IsToggled && string.IsNullOrWhiteSpace(NotifyTime))
        {
            await Toast.Make(AppResource.msg_NotifyTime, ToastDuration.Short, 14).Show();
            return;
        }

        // حفظ الإعدادات
        Tools.Notify = SwNotify.IsToggled;
        Tools.NotifyTime = NotifyTime;
        Tools.SaveNotify();

#if ANDROID
        // إلغاء جميع الإشعارات الحالية
        _notificationService.CancelAll();

        if (SwNotify.IsToggled && double.TryParse(NotifyTime, NumberStyles.Any, CultureInfo.InvariantCulture, out double hours) && hours > 0)
        {
            ScheduleNotificationEveryHours(hours);
        }
#endif

        // عرض رسالة تأكيد الحفظ
        await Toast.Make(AppResource.msg_Saved, ToastDuration.Short, 14).Show();
    }

    #region Notify
    private async Task<byte[]> GetImageBytesAsync(string fileName)
    {
        var imageStream = await FileSystem.OpenAppPackageFileAsync(fileName);
        if (imageStream == null) return Array.Empty<byte>();

        using var ms = new MemoryStream();
        await imageStream.CopyToAsync(ms);
        return ms.ToArray();
    }

    public async Task ShowNotify()
    {
        var imageBytes = await GetImageBytesAsync("notifyicon.png");
        _tapCount++;

        var request = new NotificationRequest
        {
            NotificationId = 100 + _tapCount,
            Title = AppResource.lblreminder,
            Subtitle = $"Tap Count: {_tapCount}",
            Description = $"Tap Count: {_tapCount}",
            BadgeNumber = _tapCount,
            Image = { Binary = imageBytes },
            CategoryType = NotificationCategoryType.Status
        };

        try
        {
            if (!await _notificationService.AreNotificationsEnabled())
            {
                bool granted = await _notificationService.RequestNotificationPermission();
                if (!granted)
                {
                    await DisplayAlertAsync("Permission Denied", "Notifications are not enabled. Please enable them from settings.", "OK");
                    return;
                }
            }

            await _notificationService.Show(request);
        }
        catch (Exception)
        {
            await DisplayAlertAsync("Error", "Failed to show notification. Please try again.", "OK");
        }
    }

    private async void ScheduleNotificationEveryHours(double hoursN)
    {
        const int reminderNotificationId = 1001;
        var notification = new NotificationRequest
        {
            NotificationId = reminderNotificationId,
            CategoryType = NotificationCategoryType.Alarm,
            Title = AppResource.lblreminder,
            Description = AppResource.msgreminder,
            Schedule = new NotificationRequestSchedule
            {
                NotifyTime = DateTime.Now.AddSeconds(3), // وقت بدء الإشعار
                RepeatType = NotificationRepeat.TimeInterval,
                NotifyRepeatInterval = TimeSpan.FromHours(hoursN) // تكرار الإشعار كل عدد الساعات المحددة
            }
        };

        // عرض الإشعار
        try
        {
            if (!await _notificationService.AreNotificationsEnabled())
            {
                bool granted = await _notificationService.RequestNotificationPermission();
                if (!granted)
                {
                    await DisplayAlertAsync("Permission Denied", "Notifications are not enabled. Please enable them from settings.", "OK");
                    return;
                }
            }

            await _notificationService.Show(notification);
        }
        catch (Exception)
        {
            await DisplayAlertAsync("Error", "Failed to show notification. Please try again.", "OK");
        }
    }


    #endregion
}
