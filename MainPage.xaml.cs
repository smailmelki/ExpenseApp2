using ExpenseApp.Classes;
using ExpenseApp.Pages;

namespace ExpenseApp
{
    public partial class MainPage : ContentPage
    {
        public MainPage()
        {
            InitializeComponent();
            if (Application.Current != null)
                Application.Current.UserAppTheme = Tools.Mode == "Dark" ? AppTheme.Dark : AppTheme.Light;
            Shell.Current.GoToAsync($"//{nameof(HomePage)}");
        }      
    }
}
