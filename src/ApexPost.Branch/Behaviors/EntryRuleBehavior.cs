namespace ApexPost.Branch.Behaviors;

/// <summary>
/// Checks an Entry while the user types. The page binds the field's IsInvalid to <see cref="IsValid"/>. An empty Entry
/// is not marked: nothing is wrong with a form that has just opened.
/// </summary>
public abstract class EntryRuleBehavior : Behavior<Entry>
{
    private static readonly BindablePropertyKey IsValidPropertyKey =
        BindableProperty.CreateReadOnly(nameof(IsValid), typeof(bool), typeof(EntryRuleBehavior), true);

    public static readonly BindableProperty IsValidProperty = IsValidPropertyKey.BindableProperty;

    public bool IsValid
    {
        get => (bool)GetValue(IsValidProperty);
        private set => SetValue(IsValidPropertyKey, value);
    }

    /// <summary>The text as it may stand in the Entry. Unless a rule changes it, that is what was typed.</summary>
    protected virtual string Clean(string text) => text;

    protected abstract bool Matches(string text);

    protected override void OnAttachedTo(Entry bindable)
    {
        base.OnAttachedTo(bindable);
        bindable.TextChanged += OnTextChanged;
        Check(bindable);
    }

    protected override void OnDetachingFrom(Entry bindable)
    {
        bindable.TextChanged -= OnTextChanged;
        base.OnDetachingFrom(bindable);
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e) => Check((Entry)sender!);

    private void Check(Entry entry)
    {
        var text = entry.Text ?? string.Empty;
        var clean = Clean(text);
        IsValid = clean.Length == 0 || Matches(clean);
        // Not here: the platform is still busy with the key that was pressed, and would move the cursor afterwards.
        if (clean != text) entry.Dispatcher.Dispatch(() => Tidy(entry));
    }

    /// <summary>
    /// Replaces the text by the clean one and leaves the cursor behind the same character. It reads both again, because
    /// on a slow device more may have been typed since: a digit must never end up in another place.
    /// </summary>
    private void Tidy(Entry entry)
    {
        var text = entry.Text ?? string.Empty;
        var clean = Clean(text);
        if (clean == text) return;
        var cursor = Clean(text[..Math.Clamp(entry.CursorPosition, 0, text.Length)]).Length;
        entry.Text = clean;
        entry.CursorPosition = cursor;
        // The Entry may believe that the cursor is there already; the platform's own field is what counts.
        entry.Handler?.UpdateValue(nameof(ITextInput.CursorPosition));
    }
}
