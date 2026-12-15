using ApexPost.Admin.Components.Shared;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace ApexPost.Admin.Tests.Components;

/// <summary>SF-22: the password field binds like any input but never writes the password into the page.</summary>
public sealed class PasswordInputTests : BunitContext
{
    private const string TypedPassword = "typed-into-the-field, test only";

    [Fact]
    public void A_bound_password_is_never_rendered_as_the_value()
    {
        var model = new SignInModel { Password = TypedPassword };

        var input = RenderField(model).Find("input");

        Assert.Equal("password", input.GetAttribute("type"));
        Assert.False(input.HasAttribute("value"));
        Assert.DoesNotContain(TypedPassword, input.OuterHtml, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(input.GetAttribute("name")));
        Assert.Equal("current-password", input.GetAttribute("autocomplete"));
        Assert.Contains("form-control", input.GetAttribute("class"), StringComparison.Ordinal);
    }

    [Fact]
    public void What_is_typed_still_reaches_the_model_and_is_not_rendered_back()
    {
        var model = new SignInModel();
        var field = RenderField(model);

        field.Find("input").Change(TypedPassword);

        Assert.Equal(TypedPassword, model.Password);
        Assert.False(field.Find("input").HasAttribute("value"));
        Assert.DoesNotContain(TypedPassword, field.Markup, StringComparison.Ordinal);
    }

    private IRenderedComponent<CascadingValue<EditContext>> RenderField(SignInModel model) =>
        Render<CascadingValue<EditContext>>(parameters => parameters
            .Add(p => p.Value, new EditContext(model))
            .AddChildContent<PasswordInput>(input => input
                .Add(p => p.Value, model.Password)
                .Add(p => p.ValueChanged, value => model.Password = value)
                .Add(p => p.ValueExpression, () => model.Password)
                .AddUnmatched("class", "form-control")
                .AddUnmatched("autocomplete", "current-password")));

    private sealed class SignInModel
    {
        public string? Password { get; set; }
    }
}
