using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using WinUIBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using WinUIColors = Microsoft.UI.Colors;
using WinUIControl = Microsoft.UI.Xaml.Controls.Control;
using WinUIThickness = Microsoft.UI.Xaml.Thickness;

namespace ApexPost.Branch.Handlers;

internal static partial class HandlerCustomisations
{
    // Entry -> EntryHandler -> WinUI TextBox. The template reads these resources in its hover and focus states, so
    // setting the properties alone would bring the frame back as soon as the pointer is over the field.
    static partial void CustomiseEntry() =>
        EntryHandler.Mapper.AppendToMapping(MappingKey, (handler, _) => RemoveFrame(
            handler.PlatformView,
            "TextControlBorderThemeThickness",
            "TextControlBorderThemeThicknessFocused",
            "TextControlBackground",
            "TextControlBackgroundPointerOver",
            "TextControlBackgroundFocused",
            "TextControlBackgroundDisabled"));

    // Picker -> PickerHandler -> WinUI ComboBox.
    static partial void CustomisePicker()
    {
        // .NET MAUI shows the Title as a ComboBox header above the list, which makes the field twice as tall. As a
        // placeholder it looks the same as on Android.
        PickerHandler.Mapper.ModifyMapping(nameof(IPicker.Title), (handler, picker, _) => handler.PlatformView.PlaceholderText = picker.Title);
        PickerHandler.Mapper.ModifyMapping(nameof(IPicker.TitleColor), (handler, picker, _) =>
        {
            if (picker.TitleColor is { } color) handler.PlatformView.PlaceholderForeground = new WinUIBrush(color.ToWindowsColor());
        });
        PickerHandler.Mapper.AppendToMapping(MappingKey, (handler, _) => RemoveFrame(
            handler.PlatformView,
            "ComboBoxBorderThemeThickness",
            "ComboBoxBackgroundBorderThicknessFocused",
            "ComboBoxBackground",
            "ComboBoxBackgroundPointerOver",
            "ComboBoxBackgroundPressed",
            "ComboBoxBackgroundDisabled"));
    }

    // Button -> ButtonHandler -> WinUI Button. A desktop user moves with the Tab key, so the focus must be easy to see.
    static partial void CustomiseButton() =>
        ButtonHandler.Mapper.AppendToMapping(MappingKey, (handler, _) =>
        {
            handler.PlatformView.UseSystemFocusVisuals = true;
            handler.PlatformView.FocusVisualPrimaryBrush = new WinUIBrush(Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xB7, 0x03));
            handler.PlatformView.FocusVisualPrimaryThickness = new WinUIThickness(3);
            handler.PlatformView.FocusVisualMargin = new WinUIThickness(-3);
        });

    private static void RemoveFrame(WinUIControl view, params ReadOnlySpan<string> resourceKeys)
    {
        var transparent = new WinUIBrush(WinUIColors.Transparent);
        view.BorderThickness = new WinUIThickness(0);
        view.Background = transparent;
        view.Padding = new WinUIThickness(0, view.Padding.Top, 0, view.Padding.Bottom);
        foreach (var key in resourceKeys)
        {
            view.Resources[key] = key.Contains("Thickness", StringComparison.Ordinal) ? new WinUIThickness(0) : transparent;
        }
    }
}
