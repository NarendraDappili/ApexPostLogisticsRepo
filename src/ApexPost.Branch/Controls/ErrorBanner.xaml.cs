using System.Windows.Input;

namespace ApexPost.Branch.Controls;

/// <summary>What went wrong, with "Try again" when that can help. It takes no space while there is no message.</summary>
public partial class ErrorBanner : ContentView
{
    public static readonly BindableProperty MessageProperty =
        BindableProperty.Create(nameof(Message), typeof(string), typeof(ErrorBanner));

    public static readonly BindableProperty CanRetryProperty =
        BindableProperty.Create(nameof(CanRetry), typeof(bool), typeof(ErrorBanner), false);

    public static readonly BindableProperty RetryCommandProperty =
        BindableProperty.Create(nameof(RetryCommand), typeof(ICommand), typeof(ErrorBanner));

    public ErrorBanner()
    {
        InitializeComponent();
    }

    public string? Message
    {
        get => (string?)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public bool CanRetry
    {
        get => (bool)GetValue(CanRetryProperty);
        set => SetValue(CanRetryProperty, value);
    }

    public ICommand? RetryCommand
    {
        get => (ICommand?)GetValue(RetryCommandProperty);
        set => SetValue(RetryCommandProperty, value);
    }
}
