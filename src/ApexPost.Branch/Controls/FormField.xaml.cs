namespace ApexPost.Branch.Controls;

/// <summary>
/// A labelled input of a form: the label above, a border that shows focus and errors, and the API's validation message
/// below. The input is the field's content, so each page still chooses its own Entry or Picker and its keyboard.
/// </summary>
public partial class FormField : ContentView
{
    public static readonly BindableProperty LabelProperty =
        BindableProperty.Create(nameof(Label), typeof(string), typeof(FormField), string.Empty, propertyChanged: OnLabelChanged);

    public static readonly BindableProperty ErrorProperty =
        BindableProperty.Create(nameof(Error), typeof(string), typeof(FormField));

    private static readonly BindablePropertyKey IsInputFocusedPropertyKey =
        BindableProperty.CreateReadOnly(nameof(IsInputFocused), typeof(bool), typeof(FormField), false);

    public static readonly BindableProperty IsInputFocusedProperty = IsInputFocusedPropertyKey.BindableProperty;

    private View? _input;

    public FormField()
    {
        InitializeComponent();
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>The message under the field, or null when there is nothing wrong with it.</summary>
    public string? Error
    {
        get => (string?)GetValue(ErrorProperty);
        set => SetValue(ErrorProperty, value);
    }

    public bool IsInputFocused => (bool)GetValue(IsInputFocusedProperty);

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName != nameof(Content) || Content == _input) return;

        if (_input is not null)
        {
            _input.Focused -= OnInputFocusChanged;
            _input.Unfocused -= OnInputFocusChanged;
        }

        _input = Content;
        if (_input is null) return;
        _input.Focused += OnInputFocusChanged;
        _input.Unfocused += OnInputFocusChanged;
        DescribeInput();
    }

    private static void OnLabelChanged(BindableObject field, object oldValue, object newValue) => ((FormField)field).DescribeInput();

    private void OnInputFocusChanged(object? sender, FocusEventArgs e) => SetValue(IsInputFocusedPropertyKey, e.IsFocused);

    /// <summary>A screen reader names the input by the label above it.</summary>
    private void DescribeInput()
    {
        if (_input is not null) SemanticProperties.SetDescription(_input, Label);
    }
}
