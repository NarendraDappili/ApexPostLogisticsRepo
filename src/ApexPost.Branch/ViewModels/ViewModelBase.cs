using System.Diagnostics;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// What every screen's ViewModel shares: IsBusy while a call to the back end runs, the message when it fails, and
/// whether trying again can help. A ViewModel uses no .NET MAUI type, so it does not depend on any page.
/// </summary>
public abstract class ViewModelBase : ObservableObject
{
    private readonly List<AsyncRelayCommand> _commands = [];
    private bool _isBusy;
    private string? _errorMessage;
    private bool _canRetry;
    private Func<Task>? _lastCall;

    protected ViewModelBase(IShipmentDataService data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Data = data;
        RetryCommand = CreateCommand(_ => _lastCall?.Invoke() ?? Task.CompletedTask, _ => CanRetry);
    }

    protected IShipmentDataService Data { get; }

    /// <summary>True while a call runs: the page shows its activity indicator, and no other command can start.</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value)) RefreshCommands();
        }
    }

    /// <summary>What went wrong, in words for the user, or null.</summary>
    public string? ErrorMessage
    {
        get => _errorMessage;
        protected set => SetProperty(ref _errorMessage, value);
    }

    /// <summary>True when the same call may work a moment later: the server was not reached or had a problem.</summary>
    public bool CanRetry
    {
        get => _canRetry;
        private set
        {
            if (SetProperty(ref _canRetry, value)) RetryCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>Repeats the call that failed, whether it was a load or a save.</summary>
    public AsyncRelayCommand RetryCommand { get; }

    /// <summary>A command that calls the back end. It cannot run while any command of this ViewModel is running.</summary>
    protected AsyncRelayCommand CreateCommand(Func<Task> call, Func<bool>? canExecute = null)
    {
        ArgumentNullException.ThrowIfNull(call);
        return CreateCommand(_ => RunAsync(call), _ => canExecute?.Invoke() ?? true);
    }

    /// <summary>The same for a command that takes a parameter, such as the tapped shipment.</summary>
    protected AsyncRelayCommand CreateCommand<T>(Func<T, Task> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        return CreateCommand(parameter => RunAsync(() => call((T)parameter!)), parameter => parameter is T);
    }

    /// <summary>A command that only moves to another page or asks a question. It too waits while a call runs.</summary>
    protected AsyncRelayCommand CreateNavigationCommand(Func<Task> navigate)
    {
        ArgumentNullException.ThrowIfNull(navigate);
        return CreateCommand(_ => NavigateAsync(navigate), _ => true);
    }

    /// <summary>
    /// A command that only moves to another page and works even while a call runs, such as a tile on the dashboard
    /// while its totals load. The parameter is the bound CommandParameter.
    /// </summary>
    protected AsyncRelayCommand CreateMoveCommand(Func<object?, Task> navigate)
    {
        ArgumentNullException.ThrowIfNull(navigate);
        return new AsyncRelayCommand(parameter => NavigateAsync(() => navigate(parameter)));
    }

    /// <summary>Makes every command check again whether it can run; called when something they depend on changes.</summary>
    protected void RefreshCommands()
    {
        foreach (var command in _commands) command.RaiseCanExecuteChanged();
    }

    /// <summary>A validation error for the fields of a form. A ViewModel with a form shows each one next to its field.</summary>
    protected virtual void ShowFieldErrors(IReadOnlyDictionary<string, string> errors)
    {
    }

    /// <summary>Removes the last failure's messages, before a new call starts.</summary>
    protected virtual void ClearErrors()
    {
        ErrorMessage = null;
        CanRetry = false;
    }

    private AsyncRelayCommand CreateCommand(Func<object?, Task> execute, Func<object?, bool> canExecute)
    {
        var command = new AsyncRelayCommand(execute, parameter => !IsBusy && canExecute(parameter));
        _commands.Add(command);
        return command;
    }

    /// <summary>
    /// Moves to another page. A command runs as "async void", so an error here would close the app: the user keeps the
    /// screen and sees a message instead, and the developer sees the cause.
    /// </summary>
    private async Task NavigateAsync(Func<Task> navigate)
    {
        try
        {
            await navigate();
        }
        catch (Exception unexpected)
        {
            Debug.WriteLine(unexpected);
            ErrorMessage = UserMessages.Unexpected;
        }
    }

    /// <summary>Runs one call to the back end: IsBusy around it, and a message instead of a crash when it fails.</summary>
    private async Task RunAsync(Func<Task> call)
    {
        _lastCall = () => RunAsync(call);
        ClearErrors();
        IsBusy = true;
        try
        {
            await call();
        }
        catch (DataServiceException failure) when (failure.Error == DataServiceError.SessionExpired)
        {
            // Nothing to show here: App has already heard SessionExpired and is opening the sign-in page.
        }
        catch (DataServiceException failure)
        {
            ErrorMessage = UserMessages.For(failure);
            CanRetry = failure.Error is DataServiceError.Unreachable or DataServiceError.ServerProblem;
            ShowFieldErrors(failure.FieldErrors);
        }
        catch (Exception unexpected)
        {
            // A mistake in the app itself. The user keeps the screen and what they typed; the developer sees the cause.
            Debug.WriteLine(unexpected);
            ErrorMessage = UserMessages.Unexpected;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
