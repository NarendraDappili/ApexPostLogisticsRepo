using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The one scanner page, for three purposes: "scanner?purpose=find" opens the shipment itself; "intake" and "bag"
/// return the number to the page that opened the scanner. For now the number is typed; the camera comes with UC1.
/// </summary>
public sealed partial class ScannerViewModel(IShipmentDataService data, INavigationService navigation)
    : ViewModelBase(data, navigation), IQueryAttributable
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    public partial ScanPurpose Purpose { get; private set; } = ScanPurpose.Find;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseNumberCommand))]
    public partial string Number { get; set; } = string.Empty;

    /// <summary>The number the back end does not know, which can now be created; null otherwise.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateShipmentCommand))]
    public partial string? UnknownNumber { get; private set; }

    public string Hint => Purpose switch
    {
        ScanPurpose.Intake => "Enter the number of the parcel to receive.",
        ScanPurpose.Bag => "Enter the number of the parcel to add to the bag.",
        _ => "Enter a tracking number to open its shipment.",
    };

    protected override IRelayCommand[] WaitingCommands => [UseNumberCommand, CreateShipmentCommand];

    private bool CanUseNumber => IsIdle && !string.IsNullOrWhiteSpace(Number);

    private bool CanCreate => IsIdle && UnknownNumber is not null;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (Enum.TryParse<ScanPurpose>(query.Text(RouteParameters.Purpose), ignoreCase: true, out var purpose)) Purpose = purpose;
    }

    partial void OnNumberChanged(string value) => UnknownNumber = null;

    [RelayCommand(CanExecute = nameof(CanUseNumber))]
    private Task UseNumberAsync()
    {
        var number = Number.Trim().ToUpperInvariant();
        return Purpose == ScanPurpose.Find
            ? RunAsync(() => FindAsync(number))
            : NavigateAsync(() => Navigation.ReturnAsync(Routes.Scanner, RouteParameters.ScannedValue, number));
    }

    /// <summary>The scanner closes first, so it is not still open behind the form.</summary>
    [RelayCommand(CanExecute = nameof(CanCreate))]
    private Task CreateShipmentAsync() => NavigateAsync(async () =>
    {
        var uri = Routes.Absolute(Routes.NewShipment).With(RouteParameters.TrackingNumber, UnknownNumber!);
        await Navigation.LeaveAsync(Routes.Scanner);
        await Navigation.GoToAsync(uri);
    });

    private async Task FindAsync(string number)
    {
        UnknownNumber = null;
        try
        {
            await Data.GetShipmentAsync(number);
        }
        catch (DataServiceException failure) when (failure.Error == DataServiceError.NotFound)
        {
            UnknownNumber = number;
            return;
        }

        // The details take the scanner's place, so Back returns to where the scan was started.
        await Navigation.LeaveAsync(Routes.Scanner, Routes.Replace(Routes.ShipmentDetails).With(RouteParameters.TrackingNumber, number));
    }

    protected override void ClearErrors()
    {
        base.ClearErrors();
        UnknownNumber = null;
    }
}
