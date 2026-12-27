namespace ApexPost.Branch.Themes;

/// <summary>The app's theme, for the settings. A ViewModel uses this and not the Application.</summary>
public interface IThemeService
{
    bool IsDark { get; }

    /// <summary>Shows the theme at once and keeps it for the next start.</summary>
    void Use(bool dark);
}

public sealed class ThemeService : IThemeService
{
    public bool IsDark => Application.Current!.UserAppTheme == AppTheme.Dark;

    public void Use(bool dark) => AppThemes.Choose(Application.Current!, dark ? AppTheme.Dark : AppTheme.Light);
}
