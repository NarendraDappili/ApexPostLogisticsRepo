using System.Windows.Input;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// Runs a ViewModel's command each time the page appears, so a page loads its data without any code-behind:
/// <c>&lt;behaviors:AppearingBehavior Command="{Binding LoadCommand}" /&gt;</c>.
/// </summary>
public sealed class AppearingBehavior : Behavior<ContentPage>
{
    public static readonly BindableProperty CommandProperty =
        BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(AppearingBehavior));

    private ContentPage? _page;

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override void OnAttachedTo(ContentPage bindable)
    {
        base.OnAttachedTo(bindable);
        _page = bindable;
        // A behavior is not part of the visual tree, so it does not inherit the page's BindingContext.
        BindingContext = bindable.BindingContext;
        bindable.BindingContextChanged += OnBindingContextChanged;
        bindable.Appearing += OnAppearing;
    }

    protected override void OnDetachingFrom(ContentPage bindable)
    {
        bindable.BindingContextChanged -= OnBindingContextChanged;
        bindable.Appearing -= OnAppearing;
        _page = null;
        base.OnDetachingFrom(bindable);
    }

    private void OnBindingContextChanged(object? sender, EventArgs e) => BindingContext = _page?.BindingContext;

    private void OnAppearing(object? sender, EventArgs e)
    {
        if (Command?.CanExecute(null) == true) Command.Execute(null);
    }
}
