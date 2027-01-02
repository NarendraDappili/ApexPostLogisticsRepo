using ApexPost.Branch.Handlers;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.Themes;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;
using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Storage;
using ZXing.Net.Maui.Controls;

namespace ApexPost.Branch;

/// <summary>Builds the app. Each platform's own entry point (under Platforms) calls <see cref="CreateMauiApp"/>.</summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseBarcodeReader()
#if ANDROID
            .ConfigureMauiHandlers(handlers => handlers.AddHandler<DatePicker, BranchDatePickerHandler>())
#endif
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                fonts.AddFont("MaterialIcons-Regular.ttf", Resources.Icons.Font);
            });

        AddServices(builder.Services);
        AddPages(builder.Services);
        Routes.Register();
        HandlerCustomisations.Register();

        return builder.Build();
    }

    private static void AddServices(IServiceCollection services)
    {
        // The one place that chooses where the data comes from: the API, or with -p:SampleData=true the sample data.
#if SAMPLE_DATA
        services.AddSingleton<IShipmentDataService>(_ => new InMemoryShipmentDataService(TimeSpan.FromMilliseconds(400)));
#else
        services.AddSingleton<IShipmentDataService>(provider => new ApiShipmentDataService(new Uri(ApiAddress.Value), provider.GetRequiredService<ITokenStorageService>()));
#endif
        services.AddSingleton(SecureStorage.Default);
        services.AddSingleton<ITokenStorageService, TokenStorageService>();
        services.AddSingleton<IDeviceIdService, DeviceIdService>();
        services.AddSingleton<INavigationService, ShellNavigationService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IDeviceAccess, DeviceAccess>();
        services.AddSingleton<IScanFeedback, ScanFeedback>();
        services.AddSingleton<IPhotoService, PhotoService>();
        services.AddSingleton<ILocationService, LocationService>();
        services.AddSingleton<IIntakeStore, IntakeStore>();
        services.AddSingleton<IDispatchBagStore, DispatchBagStore>();
        services.AddSingleton<IBranchDirectory, BranchDirectory>();
        services.AddSingleton<ICsvFilePicker, CsvFilePicker>();
        services.AddSingleton(FileSaver.Default);
    }

    /// <summary>Shell creates a page from its route; the page gets its ViewModel, and the ViewModel its services, from here.</summary>
    private static void AddPages(IServiceCollection services)
    {
        services.AddTransient<AppShell>();
        services.AddTransient<SignInPage>().AddTransient<SignInViewModel>();
        services.AddTransient<DashboardPage>().AddTransient<DashboardViewModel>();
        services.AddTransient<ShipmentsPage>().AddTransient<ShipmentsViewModel>();
        services.AddTransient<CreateShipmentPage>().AddTransient<CreateShipmentViewModel>();
        services.AddTransient<SettingsPage>().AddTransient<SettingsViewModel>();
        services.AddTransient<ShipmentDetailsPage>().AddTransient<ShipmentDetailsViewModel>();
        services.AddTransient<EditShipmentPage>().AddTransient<EditShipmentViewModel>();
        services.AddTransient<ScannerPage>().AddTransient<ScannerViewModel>();
        services.AddTransient<LabelPage>().AddTransient<LabelViewModel>();
        services.AddTransient<IntakePage>().AddTransient<IntakeViewModel>();
        services.AddTransient<DispatchBagPage>().AddTransient<DispatchBagViewModel>();
        services.AddTransient<BagSummaryPage>().AddTransient<BagSummaryViewModel>();
        services.AddTransient<CsvImportPage>().AddTransient<CsvImportViewModel>();
        services.AddTransient<BranchFinderPage>().AddTransient<BranchFinderViewModel>();
        services.AddTransient<DayReportPage>().AddTransient<DayReportViewModel>();
    }
}
