
using ExpenseApp.Classes;
using System.Globalization;

namespace ExpenseApp
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();

            // تعيين اللغة الافتراضية
            CultureInfo.CurrentUICulture =
                CultureManeger.GetCultureInfo(Tools.Long);
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell());
        }
    }
}
