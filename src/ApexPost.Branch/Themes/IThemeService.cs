namespace ApexPost.Branch.Themes;

/// <summary>The app's theme, for the settings. A ViewModel uses this and not the Application.</summary>
public interface IThemeService
{
    ThemeMode Mode { get; }

    /// <summary>Shows the theme at once and keeps the choice for the next start.</summary>
    void Use(ThemeMode mode);
}

public sealed class ThemeService : IThemeService
{
    public ThemeMode Mode => AppThemes.Chosen;

    public void Use(ThemeMode mode) => AppThemes.Choose(Application.Current!, mode);
}
