using ApexPost.Branch.Handlers;
using CommunityToolkit.Maui;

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
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                fonts.AddFont("MaterialIcons-Regular.ttf", Resources.Icons.Font);
            });

        HandlerCustomisations.Register();

        return builder.Build();
    }
}
