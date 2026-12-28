namespace ApexPost.Branch.Handlers;

/// <summary>
/// Changes to the native controls that XAML has no property for, made through each control's handler mapper. The
/// platform code is in Platforms/Android and Platforms/Windows; each platform compiles only its own half.
/// </summary>
internal static partial class HandlerCustomisations
{
    private const string MappingKey = "ApexPost";

    /// <summary>Called once at start-up, before any control exists, so it applies to every page.</summary>
    public static void Register()
    {
        CustomiseEntry();
        CustomiseEditor();
        CustomisePicker();
        CustomiseButton();
        CustomiseBorder();
        CustomiseRadioButton();
    }

    /// <summary>No native frame or underline: the app's FormField draws the same border on both platforms.</summary>
    static partial void CustomiseEntry();

    /// <summary>The same as for an Entry: only the FormField draws a border.</summary>
    static partial void CustomiseEditor();

    /// <summary>The same for the Picker, so it lines up with the entries of a form.</summary>
    static partial void CustomisePicker();

    /// <summary>Android: no shadow and no all-capitals text. Windows: the keyboard focus ring in the brand colour.</summary>
    static partial void CustomiseButton();

    /// <summary>Windows: a thin border line stays sharp instead of being spread over two or three pixels.</summary>
    static partial void CustomiseBorder();

    /// <summary>The circle in the theme's Primary colour; .NET MAUI only offers the colour of the text.</summary>
    static partial void CustomiseRadioButton();

    /// <summary>A colour of the theme in use, for native parts that no {DynamicResource} reaches.</summary>
    internal static Color ThemeColor(string key) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color ? color : Colors.Gray;
}
