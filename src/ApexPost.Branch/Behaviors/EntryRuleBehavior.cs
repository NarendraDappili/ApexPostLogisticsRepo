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
        Check(bindable, string.Empty);
    }

    protected override void OnDetachingFrom(Entry bindable)
    {
        bindable.TextChanged -= OnTextChanged;
        base.OnDetachingFrom(bindable);
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e) => Check((Entry)sender!, e.OldTextValue ?? string.Empty);

    private void Check(Entry entry, string before)
    {
        var text = entry.Text ?? string.Empty;
        var clean = Clean(text);
        if (clean != text)
        {
            // This raises TextChanged again, and that call checks the clean text.
            entry.Text = clean;
            var cursor = Clean(text[..EndOfChange(before, text)]).Length;
            // At once, for a scanner that types faster than a dispatched call runs, and again later, because Windows moves
            // the cursor itself once this event is over. Not if more was typed by then.
            PlaceCursor(entry, cursor);
            entry.Dispatcher.Dispatch(() =>
            {
                if (entry.Text == clean) PlaceCursor(entry, cursor);
            });
            return;
        }

        IsValid = text.Length == 0 || Matches(text);
    }

    private static void PlaceCursor(Entry entry, int position)
    {
        entry.CursorPosition = position;
        // The Entry may believe that the cursor is there already; the platform's own field is what counts.
        entry.Handler?.UpdateValue(nameof(ITextInput.CursorPosition));
    }

    /// <summary>Where the typed or pasted part ends in the new text, which is where the cursor belongs.</summary>
    private static int EndOfChange(string before, string after)
    {
        var start = before.AsSpan().CommonPrefixLength(after);
        var end = after.Length;
        for (var old = before.Length; end > start && old > start && after[end - 1] == before[old - 1]; old--) end--;
        return end;
    }
}
