namespace ApexPost.Branch.Themes;

/// <summary>
/// Switches the whole app between the light and the dark theme while it runs. Every themed colour is a
/// {DynamicResource}, so replacing the dictionary that defines them repaints the open pages at once.
/// </summary>
public static class AppThemes
{
    // Only the word Light or Dark is stored, in the app's own preferences on the device.
    private const string PreferenceKey = "theme";

    /// <summary>The theme the user chose in Settings, kept from an earlier start; the device's own until they choose.</summary>
    public static AppTheme Chosen(AppTheme deviceTheme) => Preferences.Default.Get(PreferenceKey, string.Empty) switch
    {
        nameof(AppTheme.Dark) => AppTheme.Dark,
        nameof(AppTheme.Light) => AppTheme.Light,
        _ => deviceTheme,
    };

    /// <summary>The switch in Settings: shows the theme at once and keeps it for the next start.</summary>
    public static void Choose(Application app, AppTheme theme)
    {
        Apply(app, theme);
        Preferences.Default.Set(PreferenceKey, theme.ToString());
    }

    public static void Apply(Application app, AppTheme theme)
    {
        ArgumentNullException.ThrowIfNull(app);

        ResourceDictionary next = theme == AppTheme.Dark ? new DarkTheme() : new LightTheme();
        var dictionaries = app.Resources.MergedDictionaries;
        var previous = dictionaries.Where(dictionary => dictionary is LightTheme or DarkTheme).ToList();

        // The new one first, so no colour is missing at any moment.
        dictionaries.Add(next);
        foreach (var dictionary in previous) dictionaries.Remove(dictionary);

        // The parts each platform draws itself, such as a picker's list and the keyboard, follow this.
        app.UserAppTheme = theme;
    }
}
