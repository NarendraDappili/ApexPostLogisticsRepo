using Android.Content.Res;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace ApexPost.Branch.Handlers;

internal static partial class HandlerCustomisations
{
    // Entry -> EntryHandler -> AppCompatEditText. Its underline is the EditText's background drawable.
    static partial void CustomiseEntry() =>
        EntryHandler.Mapper.AppendToMapping(MappingKey, (handler, _) => RemoveUnderline(handler.PlatformView));

    // Editor -> EditorHandler -> an EditText of several lines.
    static partial void CustomiseEditor() =>
        EditorHandler.Mapper.AppendToMapping(MappingKey, (handler, _) => RemoveUnderline(handler.PlatformView));

    // Picker -> PickerHandler -> MauiPicker, which is an EditText too.
    static partial void CustomisePicker() =>
        PickerHandler.Mapper.AppendToMapping(MappingKey, (handler, _) => RemoveUnderline(handler.PlatformView));

    // Button -> ButtonHandler -> MaterialButton.
    static partial void CustomiseButton() =>
        ButtonHandler.Mapper.AppendToMapping(MappingKey, (handler, _) =>
        {
            handler.PlatformView.StateListAnimator = null;
            handler.PlatformView.Elevation = 0;
            handler.PlatformView.SetAllCaps(false);
        });

    // RadioButton -> RadioButtonHandler -> AppCompatRadioButton. The mapping of the text colour runs again on each change
    // of the theme, because that colour is a DynamicResource, so the circle changes with it.
    static partial void CustomiseRadioButton() =>
        RadioButtonHandler.Mapper.AppendToMapping(nameof(ITextStyle.TextColor), (handler, _) =>
        {
            if (handler.PlatformView is not Android.Widget.CompoundButton circle) return;
            circle.ButtonTintList = new ColorStateList(
                [[Android.Resource.Attribute.StateChecked], []],
                [ThemeColor("Primary").ToPlatform(), ThemeColor("TextSecondary").ToPlatform()]);
        });

    private static void RemoveUnderline(Android.Widget.EditText view)
    {
        view.Background = null;
        view.SetPadding(0, view.PaddingTop, 0, view.PaddingBottom);
    }
}
