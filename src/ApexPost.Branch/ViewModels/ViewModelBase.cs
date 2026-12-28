using System.Diagnostics;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// What every screen's ViewModel shares: IsBusy while a call to the back end runs, the message when it fails, and
/// whether trying again can help. A ViewModel knows no page: it moves by
/// route through <see cref="Navigation"/> and receives its parameters through IQueryAttributable.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    private Func<Task>? _lastCall;

    protected ViewModelBase(IShipmentDataService data, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(navigation);
        Data = data;
        Navigation = navigation;
    }

    protected IShipmentDataService Data { get; }

    protected INavigationService Navigation { get; }

    /// <summary>True while a call runs: the page shows its activity indicator, and no other command can start.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RetryCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>The opposite of IsBusy: what most commands need before they can run.</summary>
    public bool IsIdle => !IsBusy;

    /// <summary>What went wrong, in words for the user, or null.</summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; protected set; }

    /// <summary>True when the same call may work a moment later: the server was not reached or had a problem.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RetryCommand))]
    public partial bool CanRetry { get; private set; }

    /// <summary>
    /// The ViewModel's own commands that wait while a call runs. A generated property can only notify the commands of
    /// its own class, so each ViewModel lists its commands here and IsBusy notifies them.
    /// </summary>
    protected virtual IRelayCommand[] WaitingCommands => [];

    private bool CanRetryNow => IsIdle && CanRetry;

    /// <summary>Repeats the call that failed, whether it was a load or a save.</summary>
    [RelayCommand(CanExecute = nameof(CanRetryNow))]
    private Task RetryAsync() => _lastCall?.Invoke() ?? Task.CompletedTask;

    partial void OnIsBusyChanged(bool value)
    {
        foreach (var command in WaitingCommands) command.NotifyCanExecuteChanged();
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

    /// <summary>Moves to another page.</summary>
    protected Task NavigateAsync(Func<Task> navigate) => GuardAsync(navigate);

    /// <summary>
    /// Runs what is not a call to the back end, such as using the device. A command runs as "async void", so an error
    /// here would close the app: the user keeps the screen and sees a message instead, and the developer sees the cause.
    /// </summary>
    protected async Task GuardAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        try
        {
            await action();
        }
        catch (Exception unexpected)
        {
            Debug.WriteLine(unexpected);
            ErrorMessage = UserMessages.Unexpected;
        }
    }

    /// <summary>
    /// Runs one call to the back end: IsBusy around it, and a message instead of a crash when it fails. A second call
    /// is ignored while one runs, because a control may execute a command without asking CanExecute first.
    /// </summary>
    protected async Task RunAsync(Func<Task> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (IsBusy) return;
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
