using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The branches, the nearest first. Until the location is known, or when it is refused, the list is in the order of the
/// alphabet, so the page is of use without it.
/// </summary>
public sealed partial class BranchFinderViewModel(
    IShipmentDataService data,
    INavigationService navigation,
    IDeviceAccess device,
    ILocationService location,
    IBranchDirectory directory)
    : ViewModelBase(data, navigation)
{
    [ObservableProperty]
    public partial IReadOnlyList<BranchDistance> Branches { get; private set; } = [];

    /// <summary>The branch whose details are shown: the one the user tapped, or the nearest one at first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelected))]
    public partial BranchDistance? Selected { get; set; }

    public bool HasSelected => Selected is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPosition), nameof(Order))]
    public partial GeoPosition? Position { get; private set; }

    public bool HasPosition => Position is not null;

    public string Order => HasPosition ? "The nearest branch first" : "In alphabetical order";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationMessage), nameof(LocationAction))]
    public partial AccessState LocationAccess { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationMessage), nameof(LocationAction))]
    public partial LocationProblem LocationProblem { get; private set; }

    public string? LocationMessage => UserMessages.ForFinder(LocationAccess) ?? UserMessages.ForFinder(LocationProblem);

    public string? LocationAction => LocationMessage is null ? null : UserMessages.ActionFor(LocationAccess) ?? "Try again";

    protected override IRelayCommand[] WaitingCommands => [LocateCommand, ChangeLocationAccessCommand];

    /// <summary>Runs when the page appears. The user opens it to find what is near, so this is the moment to ask for the location.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        if (Branches.Count > 0) return;
        await GuardAsync(async () => Show(await directory.GetAsync()));
        await LocateAsync();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task LocateAsync() => RunAsync(async () =>
    {
        LocationProblem = LocationProblem.None;
        LocationAccess = await device.RequestAsync<Permissions.LocationWhenInUse>();
        if (LocationAccess != AccessState.Granted) return;

        var reading = await location.ReadAsync();
        LocationProblem = reading.Problem;
        // Without a new position, the last one of this page and its order stay.
        if (reading.Position is null) return;
        Position = reading.Position;
        Show(Branches.Select(row => row.Branch));
        Selected = Branches.Count > 0 ? Branches[0] : null;
    });

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ChangeLocationAccessAsync() => LocationAccess == AccessState.DeniedPermanently
        ? GuardAsync(async () =>
        {
            if (!await device.OpenSettingsAsync<Permissions.LocationWhenInUse>()) return;
            LocationAccess = AccessState.Granted;
            await LocateAsync();
        })
        : LocateAsync();

    private void Show(IEnumerable<BranchOffice> branches) =>
        Branches = branches
            .Select(branch => new BranchDistance(branch, MetersTo(branch)))
            .OrderBy(row => row.Meters)
            .ThenBy(row => row.Branch.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>As the crow flies: the way by road is longer.</summary>
    private double? MetersTo(BranchOffice branch) => Position is { } here
        ? Location.CalculateDistance(here.Latitude, here.Longitude, branch.Latitude, branch.Longitude, DistanceUnits.Kilometers) * 1000
        : null;
}
