using ExpenseApp.Resources.languag;
using System.Globalization;
using System.Linq;

namespace ExpenseApp.Classes
{
    public class CultureManeger
    {
        // قائمة العملات مع رموزها
        public List<Currency> currencies = new List<Currency>
        {
            new Currency { Name = AppResource.Cur_DZD, Symbol = AppResource.Sym_DZD, Culture = "ar-DZ" },
            new Currency { Name = AppResource.Cur_SAR, Symbol = "﷼", Culture = "ar-SA" },
            new Currency { Name = AppResource.Cur_USD, Symbol = "$", Culture = "en-US" },
            new Currency { Name = AppResource.Cur_euro, Symbol = "€", Culture = "fr-FR" },
            new Currency { Name = AppResource.Cur_GBP, Symbol = "£", Culture = "en-GB" },
            new Currency { Name = AppResource.Cur_JPY, Symbol = "¥", Culture = "ja-JP" }
        };
        /// <summary>
        /// اعادة تحميل الصفحة الرئيسية
        /// </summary>
        /// <param name="languageCode"></param>
        
public static void ChangeLanguage(string languageCode)
{
    var culture = GetCultureInfo(languageCode);

    Thread.CurrentThread.CurrentCulture = culture;
    Thread.CurrentThread.CurrentUICulture = culture;

    // تحديث ثقافة التطبيق
    CultureInfo.DefaultThreadCurrentCulture = culture;
    CultureInfo.DefaultThreadCurrentUICulture = culture;

    // إعادة إنشاء الصفحة الرئيسية لتطبيق التغييرات
    var app = Application.Current;
    var window = app?.Windows.FirstOrDefault();

    if (window != null)
    {
        window.Page = new AppShell();
    }
}


        public static CultureInfo GetCultureInfo(string culture)
        {
            CultureInfo cultureInfo = new CultureInfo(culture);
            //cultureInfo.NumberFormat.CurrencySymbol = Tools.currency;
            //AppResource.Sym_DZD
            cultureInfo.NumberFormat.CurrencySymbol = Preferences.Default.Get<string>("Caruncy", "دج");
            return cultureInfo;
            //return new CultureInfo(culture);
        }
    }
    // كائن لتمثيل العملة
    public class Currency
    {
        public string? Name { get; set; }
        public string? Symbol { get; set; }
        public string? Culture { get; set; }
    }
}
