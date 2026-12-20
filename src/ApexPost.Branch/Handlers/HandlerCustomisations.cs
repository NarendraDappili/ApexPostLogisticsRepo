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
        CustomisePicker();
        CustomiseButton();
        CustomiseBorder();
    }

    /// <summary>No native frame or underline: the app's FormField draws the same border on both platforms.</summary>
    static partial void CustomiseEntry();

    /// <summary>The same for the Picker, so it lines up with the entries of a form.</summary>
    static partial void CustomisePicker();

    /// <summary>Android: no shadow and no all-capitals text. Windows: the keyboard focus ring in the brand colour.</summary>
    static partial void CustomiseButton();

    /// <summary>Windows: a thin border line stays sharp instead of being spread over two or three pixels.</summary>
    static partial void CustomiseBorder();
}
