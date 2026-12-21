using System.Windows.Input;

namespace ApexPost.Branch.Mvvm;

/// <summary>
/// A command for work that takes time, such as an API call. While it runs it cannot start again: a second tap does
/// nothing, so a double tap on Save cannot create two shipments.
/// </summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<object?, Task> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _execute = _ => execute();
        _canExecute = canExecute is null ? null : _ => canExecute();
    }

    public AsyncRelayCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool IsRunning { get; private set; }

    public bool CanExecute(object? parameter) => !IsRunning && (_canExecute?.Invoke(parameter) ?? true);

    /// <summary>
    /// What a bound control calls. ICommand has no way to return the task, hence "async void". The work given to the
    /// command must therefore handle its own errors; ViewModelBase.RunAsync does.
    /// </summary>
    public async void Execute(object? parameter) => await ExecuteAsync(parameter);

    /// <summary>The same for callers that can wait, such as a page that loads its data when it appears.</summary>
    public async Task ExecuteAsync(object? parameter = null)
    {
        if (!CanExecute(parameter)) return;

        // Set before the first await. Taps arrive one at a time on the UI thread, so the next one already sees it.
        IsRunning = true;
        RaiseCanExecuteChanged();
        try
        {
            await _execute(parameter);
        }
        finally
        {
            IsRunning = false;
            RaiseCanExecuteChanged();
        }
    }

    /// <summary>Makes the bound controls ask <see cref="CanExecute"/> again and enable or disable themselves.</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
