using ApexPost.Courier.Navigation;
using ApexPost.Courier.Services;
using ApexPost.Courier.ViewModels;
using ApexPost.Courier.Views;
using CommunityToolkit.Maui;
using CommunityToolkit.Mvvm.Messaging;
#if ANDROID
using ApexPost.Courier.Platforms.Android.Services;
#elif WINDOWS
using ApexPost.Courier.Platforms.Windows.Services;
#endif

namespace ApexPost.Courier;

/// <summary>Builds the app and registers everything that its classes receive through their constructors.</summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            // On Windows the toolkit shows a toast only when this is switched on. Android does not need it.
            .UseMauiCommunityToolkit(options => options.SetShouldEnableSnackbarOnWindows(true))
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        AddPlatformServices(builder.Services);
        AddSharedServices(builder.Services);
        AddPages(builder.Services);
        Routes.Register();

        return builder.Build();
    }

    /// <summary>One implementation per platform, each in its own Platforms folder.</summary>
    private static void AddPlatformServices(IServiceCollection services)
    {
#if ANDROID
        services.AddSingleton<IToastService, AndroidToastService>();
        services.AddSingleton<IDeviceInfoService, AndroidDeviceInfoService>();
        services.AddSingleton<IFileShareService, AndroidFileShareService>();
#elif WINDOWS
        services.AddSingleton<IToastService, WindowsToastService>();
        services.AddSingleton<IDeviceInfoService, WindowsDeviceInfoService>();
        services.AddSingleton<IFileShareService, WindowsFileShareService>();
#endif
    }

    private static void AddSharedServices(IServiceCollection services)
    {
        services.AddSingleton<IDeliveryStore, DeliveryStore>();
        services.AddSingleton<INavigationService, ShellNavigationService>();
        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

        // .NET MAUI's own features, so that a ViewModel gets them through its constructor too.
        services.AddSingleton(Connectivity.Current);
        services.AddSingleton(DeviceInfo.Current);
        services.AddSingleton(FileSystem.Current);
        services.AddSingleton(Share.Default);
    }

    /// <summary>Shell creates a page from its route, and the page gets its ViewModel from here.</summary>
    private static void AddPages(IServiceCollection services)
    {
        services.AddTransient<DeliveriesPage>().AddTransient<DeliveriesViewModel>();
        services.AddTransient<DeliveryDetailsPage>().AddTransient<DeliveryDetailsViewModel>();
    }
}
