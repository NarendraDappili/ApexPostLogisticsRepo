using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace ApexPost.Admin.Components.Shared;

/// <summary>
/// A password field that binds like <see cref="InputText"/> (name, validation classes, two-way binding) but never writes
/// a <c>value</c> attribute, so the page cannot carry the password back to the browser (SF-22). The sign-in page is
/// rendered from the posted form; with <c>InputText</c> that rendering held the password, and because NavigateTo ends
/// the response without throwing, it went out as the body of the redirect after a successful sign-in.
/// </summary>
public sealed class PasswordInput : InputBase<string?>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "input");
        builder.AddMultipleAttributes(1, AdditionalAttributes);
        builder.AddAttribute(2, "type", "password");
        if (!string.IsNullOrEmpty(NameAttributeValue)) builder.AddAttribute(3, "name", NameAttributeValue);
        if (!string.IsNullOrEmpty(CssClass)) builder.AddAttribute(4, "class", CssClass);
        // No "value": what the user types stays in the browser's field and is only ever sent, never rendered back.
        builder.AddAttribute(5, "onchange", EventCallback.Factory.CreateBinder<string?>(this, value => CurrentValueAsString = value, CurrentValueAsString));
        builder.CloseElement();
    }

    protected override bool TryParseValueFromString(string? value, out string? result, out string validationErrorMessage)
    {
        result = value;
        validationErrorMessage = string.Empty;
        return true;
    }
}
