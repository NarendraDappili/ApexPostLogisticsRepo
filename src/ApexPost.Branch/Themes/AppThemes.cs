namespace ApexPost.Branch.Themes;

/// <summary>
/// Switches the whole app between the light and the dark theme while it runs. Every themed colour is a
/// {DynamicResource}, so replacing the dictionary that defines them repaints the open pages at once.
/// </summary>
public static class AppThemes
{
    // Only the word System, Light or Dark is stored, in the app's own preferences on the device.
    private const string PreferenceKey = "theme";

    /// <summary>The choice from Settings, kept from an earlier start; System until the user chooses.</summary>
    public static ThemeMode Chosen =>
        Enum.TryParse<ThemeMode>(Preferences.Default.Get(PreferenceKey, string.Empty), out var mode) ? mode : ThemeMode.System;

    /// <summary>Called once, when the app starts: shows the chosen theme and from then on follows the device.</summary>
    public static void Start(Application app)
    {
        ArgumentNullException.ThrowIfNull(app);
        // A static method and not a lambda: .NET MAUI keeps the target of this event weakly, so a lambda's could be
        // collected, and the app would silently stop following the device.
        app.RequestedThemeChanged += OnRequestedThemeChanged;
        Apply(app, Chosen);
    }

    /// <summary>The options in Settings: shows the theme at once and keeps the choice for the next start.</summary>
    public static void Choose(Application app, ThemeMode mode)
    {
        ArgumentNullException.ThrowIfNull(app);
        Preferences.Default.Set(PreferenceKey, mode.ToString());
        Apply(app, mode);
    }

    private static void Apply(Application app, ThemeMode mode)
    {
        // {AppThemeBinding} and the parts each platform draws itself, such as a picker's list and the keyboard, follow
        // this. Unspecified means the device's theme, which RequestedTheme then gives.
        app.UserAppTheme = mode switch
        {
            ThemeMode.Light => AppTheme.Light,
            ThemeMode.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified,
        };
        Show(app, app.RequestedTheme);
    }

    // Raised only when the theme in use changes, so not while the user has fixed it to Light or Dark.
    private static void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e) => Show((Application)sender!, e.RequestedTheme);

    private static void Show(Application app, AppTheme theme)
    {
        var dark = theme == AppTheme.Dark;
        var dictionaries = app.Resources.MergedDictionaries;
        var previous = dictionaries.Where(dictionary => dictionary is LightTheme or DarkTheme).ToList();
        if (previous is [DarkTheme] && dark || previous is [LightTheme] && !dark) return;

        // The new one first, so no colour is missing at any moment.
        dictionaries.Add(dark ? new DarkTheme() : new LightTheme());
        foreach (var dictionary in previous) dictionaries.Remove(dictionary);
    }
}
