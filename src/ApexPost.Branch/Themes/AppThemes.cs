namespace ApexPost.Branch.Themes;

/// <summary>
/// Switches the whole app between the light and the dark theme while it runs. Every themed colour is a
/// {DynamicResource}, so replacing the dictionary that defines them repaints the open pages at once.
/// </summary>
public static class AppThemes
{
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
