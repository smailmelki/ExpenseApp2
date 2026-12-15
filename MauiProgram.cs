using CommunityToolkit.Maui;
using ExpenseApp.Classes;
using ExpenseApp.Models;
using ExpenseApp.Pages;
using Microsoft.Extensions.Logging;
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;
#if ANDROID
using Plugin.LocalNotification.Core.Models.AndroidOption;
#endif
#if IOS || MACCATALYST
using Plugin.LocalNotification.Core.Models.AppleOption;
#endif

namespace ExpenseApp;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
        DatabaseInitializer.Initialize();
        Tools.Load();
        var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			})
		.UseLocalNotification(config =>
         {
             config.AddCategory(new NotificationCategory(NotificationCategoryType.Status)
             {
                 ActionList =
                     [
                         new(100)
                            {
                                Title = "Hello",
#if ANDROID
                                Android =
                                {
                                    LaunchAppWhenTapped = true,
                                    IconName =
                                    {
                                        ResourceName = "i2"
                                    }
                                },
#endif
#if IOS || MACCATALYST
                                IOS =
                                {
                                    Action = iOSActionType.Foreground
                                }
#endif
                            },
                            new(101)
                            {
                                Title = "Close",
#if ANDROID
                                Android =
                                {
                                    PendingIntentFlags = AndroidPendingIntentFlags.CancelCurrent,
                                    LaunchAppWhenTapped = false,
                                    IconName =
                                    {
                                        ResourceName = "i3"
                                    }
                                },
#endif
#if IOS || MACCATALYST
                                IOS =
                                {
                                    Action = iOSActionType.Destructive
                                }
#endif
                            }
                     ]
             })
#if ANDROID
             .AddAndroid(android =>
             {
                 android.AddChannel(new AndroidNotificationChannelRequest
                 {
                     Sound = "good_things_happen"
                 });
             })
#endif
#if IOS || MACCATALYST
             .AddiOS(iOS =>
             {
             })
#endif
             ;
         });

#if DEBUG
        builder.Logging.AddDebug();
#endif
        builder.Services.AddTransient<SettingPage>();

        return builder.Build();
	}
}
