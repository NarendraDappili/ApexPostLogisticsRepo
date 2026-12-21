using Microsoft.Maui.Handlers;

namespace ApexPost.Branch.Handlers;

internal static partial class HandlerCustomisations
{
    // Entry -> EntryHandler -> AppCompatEditText. Its underline is the EditText's background drawable.
    static partial void CustomiseEntry() =>
        EntryHandler.Mapper.AppendToMapping(MappingKey, (handler, _) => RemoveUnderline(handler.PlatformView));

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

    private static void RemoveUnderline(Android.Widget.EditText view)
    {
        view.Background = null;
        view.SetPadding(0, view.PaddingTop, 0, view.PaddingBottom);
    }
}
