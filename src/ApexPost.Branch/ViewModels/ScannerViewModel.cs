using System.ComponentModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The one scanner page, for three purposes: "scanner?purpose=find" opens the shipment itself; "intake" returns the
/// number to the page that opened the scanner; "bag" stays open, puts one parcel after another in the bag, and returns
/// their numbers at the end. A number comes from the camera, or is typed where there is no camera or the user has not
/// allowed it.
/// </summary>
public sealed partial class ScannerViewModel(
    IShipmentDataService data,
    INavigationService navigation,
    IDeviceAccess device,
    IScanFeedback feedback,
    IDispatchBagStore bags)
    : ViewModelBase(data, navigation), IQueryAttributable
{
    private const string Ready = "Hold the label inside the frame";

    // Long enough to see the frame turn green before the next page covers it.
    private static readonly TimeSpan Flash = TimeSpan.FromMilliseconds(600);

    private readonly List<string> _added = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint), nameof(IsBag), nameof(UseNumberText), nameof(CanChooseScanAgain))]
    public partial ScanPurpose Purpose { get; private set; } = ScanPurpose.Find;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseNumberCommand))]
    public partial string Number { get; set; } = string.Empty;

    /// <summary>Whether the camera may be used. It is asked for when the scanner opens, and never earlier.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCameraOn), nameof(CameraMessage), nameof(CameraAction), nameof(CanChooseScanAgain))]
    [NotifyCanExecuteChangedFor(nameof(ScanAgainCommand))]
    public partial AccessState Camera { get; private set; }

    public bool IsCameraOn => Camera == AccessState.Granted;

    public string? CameraMessage => UserMessages.ForCamera(Camera);

    public string? CameraAction => UserMessages.ActionFor(Camera);

    /// <summary>The camera reads codes now. It pauses after each one, until the user is done with it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPaused), nameof(CanChooseScanAgain))]
    [NotifyCanExecuteChangedFor(nameof(ScanAgainCommand))]
    public partial bool IsScanning { get; private set; }

    public bool IsPaused => IsCameraOn && !IsScanning;

    [ObservableProperty]
    public partial bool IsTorchOn { get; set; }

    [ObservableProperty]
    public partial ScanOutcome Outcome { get; private set; }

    /// <summary>The line under the camera's frame.</summary>
    [ObservableProperty]
    public partial string Status { get; private set; } = Ready;

    /// <summary>The content of a code that is no tracking number, or null.</summary>
    [ObservableProperty]
    public partial string? OtherCode { get; private set; }

    /// <summary>The number the back end does not know, which can now be created; null otherwise.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateShipmentCommand))]
    public partial string? UnknownNumber { get; private set; }

    public bool IsBag => Purpose == ScanPurpose.Bag;

    public string UseNumberText => IsBag ? "Add to bag" : "Continue";

    /// <summary>The live count of the bag.</summary>
    public BagCount BagCount => bags.Count;

    /// <summary>What happened to the last parcel, in words. The colour of the frame shows it only where there is a camera.</summary>
    [ObservableProperty]
    public partial string? BagMessage { get; private set; }

    [ObservableProperty]
    public partial bool IsBagMessageGood { get; private set; }

    /// <summary>In a bag the camera goes on by itself, so the button is there only when a failed call stopped it.</summary>
    public bool CanChooseScanAgain => IsPaused && (!IsBag || (IsIdle && !bags.Count.IsFull));

    public string Hint => Purpose switch
    {
        ScanPurpose.Intake => "Scan or enter the number of the parcel to receive.",
        ScanPurpose.Bag => "Scan the parcels one after another, or enter their numbers.",
        _ => "Scan or enter a tracking number to open its shipment.",
    };

    protected override IRelayCommand[] WaitingCommands => [UseNumberCommand, CreateShipmentCommand, ScanAgainCommand, FinishBagCommand];

    private bool CanUseNumber => IsIdle && TrackingNumbers.IsComplete(Number) && !(IsBag && bags.Count.IsFull);

    private bool CanScanAgain => IsIdle && IsPaused;

    private bool CanCreate => IsIdle && UnknownNumber is not null;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (Enum.TryParse<ScanPurpose>(query.Text(RouteParameters.Purpose), ignoreCase: true, out var purpose)) Purpose = purpose;
        if (IsBag && bags.Count.IsFull) ShowBag(accepted: false, UserMessages.BagFull);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsIdle)) OnPropertyChanged(nameof(CanChooseScanAgain));
    }

    partial void OnNumberChanged(string value) => UnknownNumber = null;

    /// <summary>Runs when the page appears: this is the moment the camera is needed, so the moment to ask for it.</summary>
    [RelayCommand]
    private Task StartCameraAsync() => GuardAsync(async () =>
    {
        Camera = device.CanScan ? await device.RequestAsync<Permissions.Camera>() : AccessState.NotAvailable;
        if (IsCameraOn) ScanAgain();
    });

    /// <summary>The button of the notice: asks once more, or opens the settings when Android no longer asks.</summary>
    [RelayCommand]
    private Task ChangeCameraAccessAsync() => Camera == AccessState.DeniedPermanently
        ? GuardAsync(async () =>
        {
            if (!await device.OpenSettingsAsync<Permissions.Camera>()) return;
            Camera = AccessState.Granted;
            ScanAgain();
        })
        : StartCameraAsync();

    [RelayCommand(CanExecute = nameof(CanScanAgain))]
    private void ScanAgain()
    {
        ClearErrors();
        Number = string.Empty;
        OtherCode = null;
        Outcome = ScanOutcome.None;
        Status = Ready;
        IsScanning = !(IsBag && bags.Count.IsFull);
    }

    /// <summary>A code from the camera. From here on it is the same as a typed number.</summary>
    [RelayCommand]
    private async Task ReadCodeAsync(ScanReading reading)
    {
        if (IsBag)
        {
            // A label stays in front of the camera for a moment after it was read, and that is no duplicate.
            if (!reading.IsStillInView) await RunAsync(() => AddCodeAsync(reading.Text));
            return;
        }

        IsScanning = false;
        var number = TrackingNumbers.FromCode(reading.Text);
        Status = $"{number ?? "Code"} read in {reading.Time.TotalSeconds:F2} s";
        Show(number is not null);
        if (number is null)
        {
            OtherCode = reading.Text;
            return;
        }

        Number = number;
        await Task.Delay(Flash);
        // Not when the user has scanned again or typed something else in the meantime.
        if (Number == number) await UseNumberAsync();
    }

    [RelayCommand(CanExecute = nameof(CanUseNumber))]
    private Task UseNumberAsync()
    {
        var number = Number;
        return Purpose switch
        {
            ScanPurpose.Find => RunAsync(() => FindAsync(number)),
            ScanPurpose.Bag => RunAsync(() => AddCodeAsync(number)),
            _ => NavigateAsync(() => Navigation.ReturnAsync(Routes.Scanner, RouteParameters.ScannedValue, number)),
        };
    }

    /// <summary>"Done": back to the bag, with the numbers that were added. Back does the same without them; nothing is lost.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task FinishBagAsync() => NavigateAsync(() => Navigation.ReturnAsync(Routes.Scanner, RouteParameters.ScannedValue, _added));

    /// <summary>One scan of a bag: checks the parcel, says what became of it, and lets the camera go on.</summary>
    private async Task AddCodeAsync(string code)
    {
        IsScanning = false;
        if (TrackingNumbers.FromCode(code) is not { } number) ShowBag(accepted: false, UserMessages.NoTrackingNumber);
        else if (bags.Open.Contains(number))
        {
            bags.Open.RejectDuplicate();
            ShowBag(accepted: false, $"{number} is already in the bag.");
        }
        else await AddAsync(number);

        if (Number == code) Number = string.Empty;
        await Task.Delay(Flash);
        if (IsCameraOn) Resume();
    }

    private async Task AddAsync(string number)
    {
        Status = $"Checking {number}";
        try
        {
            bags.Open.Add(await Data.GetShipmentAsync(number));
        }
        catch (DataServiceException failure) when (failure.Error == DataServiceError.NotFound)
        {
            bags.Open.RejectUnknown();
            ShowBag(accepted: false, $"There is no shipment {number}.");
            return;
        }
        catch (DataServiceException)
        {
            // The page shows the reason, with a button to try again.
            Status = $"{number} was not added";
            throw;
        }

        _added.Add(number);
        ShowBag(accepted: true, bags.Count.IsFull ? $"{number} added. {UserMessages.BagFull}" : $"{number} added.");
    }

    private void ShowBag(bool accepted, string message)
    {
        OnPropertyChanged(nameof(BagCount));
        BagMessage = message;
        IsBagMessageGood = accepted;
        Status = message;
        Show(accepted);
    }

    /// <summary>Reads on, without touching what the user is typing.</summary>
    private void Resume()
    {
        Outcome = ScanOutcome.None;
        IsScanning = !bags.Count.IsFull;
        if (IsScanning) Status = Ready;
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
            // The frame speaks about scans only, so a typed number leaves it alone.
            if (IsPaused) Show(accepted: false);
            return;
        }

        // The details take the scanner's place, so Back returns to where the scan was started.
        await Navigation.LeaveAsync(Routes.Scanner, Routes.Replace(Routes.ShipmentDetails).With(RouteParameters.TrackingNumber, number));
    }

    private void Show(bool accepted)
    {
        Outcome = accepted ? ScanOutcome.Accepted : ScanOutcome.Rejected;
        if (accepted) feedback.Accepted();
        else feedback.Rejected();
    }

    protected override void ClearErrors()
    {
        base.ClearErrors();
        UnknownNumber = null;
    }
}
