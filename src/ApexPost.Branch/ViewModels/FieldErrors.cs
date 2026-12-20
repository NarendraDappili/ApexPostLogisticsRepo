namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The validation messages of a form by the API's field name. A page binds one field's message as
/// <c>{Binding Errors[recipientPhone]}</c>; a field without an error gives null.
/// </summary>
public sealed class FieldErrors
{
    public static readonly FieldErrors None = new(new Dictionary<string, string>());

    private readonly Dictionary<string, string> _messages;

    public FieldErrors(IEnumerable<KeyValuePair<string, string>> messages) =>
        _messages = new Dictionary<string, string>(messages, StringComparer.OrdinalIgnoreCase);

    public string? this[string field] => _messages.GetValueOrDefault(field);

    /// <summary>The same messages without one field's, for when the user has started to correct it.</summary>
    public FieldErrors Without(string field) =>
        _messages.ContainsKey(field) ? new FieldErrors(_messages.Where(message => !message.Key.Equals(field, StringComparison.OrdinalIgnoreCase))) : this;
}
