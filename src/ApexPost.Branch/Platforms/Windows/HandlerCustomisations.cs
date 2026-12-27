using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using Microsoft.UI.Xaml.Media;
using WinUIBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using WinUIColors = Microsoft.UI.Colors;
using WinUIControl = Microsoft.UI.Xaml.Controls.Control;
using WinUIElement = Microsoft.UI.Xaml.UIElement;
using WinUIPath = Microsoft.UI.Xaml.Shapes.Path;
using WinUIThickness = Microsoft.UI.Xaml.Thickness;

namespace ApexPost.Branch.Handlers;

internal static partial class HandlerCustomisations
{
    // Entry -> EntryHandler -> WinUI TextBox. The template reads these resources in its hover and focus states, so
    // setting the properties alone would bring the frame back as soon as the pointer is over the field.
    static partial void CustomiseEntry() =>
        EntryHandler.Mapper.AppendToMapping(MappingKey, (handler, _) => RemoveFrame(handler.PlatformView, TextBoxFrame));

    // Editor -> EditorHandler -> a TextBox of several lines.
    static partial void CustomiseEditor() =>
        EditorHandler.Mapper.AppendToMapping(MappingKey, (handler, _) => RemoveFrame(handler.PlatformView, TextBoxFrame));

    private static readonly string[] TextBoxFrame =
    [
        "TextControlBorderThemeThickness",
        "TextControlBorderThemeThicknessFocused",
        "TextControlBackground",
        "TextControlBackgroundPointerOver",
        "TextControlBackgroundFocused",
        "TextControlBackgroundDisabled",
    ];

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

    // Border -> BorderHandler -> ContentPanel with a Path. .NET MAUI moves the drawn Path by half the line's width, and
    // WinUI then blends the finished picture over the pixels next to it. Moving the geometry before it is drawn gives a
    // sharp line.
    static partial void CustomiseBorder() =>
        BorderHandler.Mapper.AppendToMapping(MappingKey, (handler, _) =>
        {
            if (handler.PlatformView.Children.OfType<WinUIPath>().FirstOrDefault() is not { } line) return;
            MoveGeometry(line);
            line.RegisterPropertyChangedCallback(WinUIElement.RenderTransformProperty, (_, _) => MoveGeometry(line));
        });

    // RadioButton -> RadioButtonHandler -> WinUI RadioButton. Its template takes the circle's colour from these resources
    // and is not drawn again when they are replaced, so all of them share one brush of which only the colour changes. The
    // mapping of the text colour runs again on each change of the theme, because that colour is a DynamicResource.
    static partial void CustomiseRadioButton() =>
        RadioButtonHandler.Mapper.AppendToMapping(nameof(ITextStyle.TextColor), (handler, _) =>
        {
            _radioCircleBrush ??= new WinUIBrush();
            _radioCircleBrush.Color = ThemeColor("Primary").ToWindowsColor();
            // Not looked up first: a lookup also finds WinUI's own brushes, which every other control uses too.
            foreach (var key in RadioCircle) handler.PlatformView.Resources[key] = _radioCircleBrush;
        });

    private static WinUIBrush? _radioCircleBrush;

    private static readonly string[] RadioCircle =
    [
        "RadioButtonOuterEllipseCheckedFill",
        "RadioButtonOuterEllipseCheckedFillPointerOver",
        "RadioButtonOuterEllipseCheckedFillPressed",
        "RadioButtonOuterEllipseCheckedStroke",
        "RadioButtonOuterEllipseCheckedStrokePointerOver",
        "RadioButtonOuterEllipseCheckedStrokePressed",
    ];

    private static void MoveGeometry(WinUIPath line)
    {
        // A border without a line is not moved, and its filled shape must be left alone.
        if (line.RenderTransform is not TranslateTransform { X: > 0 } offset || line.Data is null) return;
        line.Data.Transform = new TranslateTransform { X = offset.X, Y = offset.Y };
        line.RenderTransform = null;
    }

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
