using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The dashboard: the totals from the back end, read again each time the page appears, and the quick actions.</summary>
public sealed partial class DashboardViewModel(IShipmentDataService data, INavigationService navigation) : ViewModelBase(data, navigation)
{
    public string Greeting => $"Hello, {Data.User?.UserName}";

    /// <summary>The numbers, or null until the first answer. A failed refresh keeps the last known ones.</summary>
    [ObservableProperty]
    public partial ShipmentTotals? Totals { get; private set; }

    protected override IRelayCommand[] WaitingCommands => [LoadCommand];

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task LoadAsync() => RunAsync(async () => Totals = await Data.GetTotalsAsync());

    // Moving to another page is not a call to the back end, so these work while the totals are still loading.
    [RelayCommand]
    private Task OpenShipmentsAsync(ShipmentStatus? status) => NavigateAsync(() =>
        Navigation.GoToAsync(Routes.Absolute(Routes.Shipments).With(RouteParameters.Status, status?.ToString() ?? RouteParameters.AllStatuses)));

    [RelayCommand]
    private Task NewShipmentAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.Absolute(Routes.NewShipment)));

    /// <summary>Without a number, so the intake page asks for a scan.</summary>
    [RelayCommand]
    private Task ReceiveAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.Intake));

    [RelayCommand]
    private Task DispatchBagAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.DispatchBag));

    [RelayCommand]
    private Task ImportAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.CsvImport));

    [RelayCommand]
    private Task FindBranchAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.BranchFinder));

    [RelayCommand]
    private Task DayReportAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.DayReport));

    [RelayCommand]
    private Task SettingsAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.Absolute(Routes.Settings)));
}
