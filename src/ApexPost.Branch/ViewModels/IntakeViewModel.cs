using System.Runtime.InteropServices;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Receives one parcel at the counter: photo, condition, notes and place. "intake?trackingNumber=APX-12345678" comes from
/// the details; without a number the page asks for a scan, and the scanner returns the number.
/// </summary>
public sealed partial class IntakeViewModel(
    IShipmentDataService data,
    INavigationService navigation,
    IDeviceAccess device,
    IPhotoService photos,
    ILocationService location,
    IIntakeStore intakes)
    : ViewModelBase(data, navigation), IQueryAttributable
{
    [ObservableProperty]
    public partial string TrackingNumber { get; private set; } = string.Empty;

    /// <summary>The parcel's shipment, once the back end has confirmed the number.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShipment), nameof(CanChange))]
    public partial Shipment? Shipment { get; private set; }

    public bool HasShipment => Shipment is not null;

    /// <summary>Opened without a number, so the parcel is scanned first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanScan))]
    public partial bool IsScanNeeded { get; private set; } = true;

    public bool CanScan => IsScanNeeded && !IsSaved;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PhotoFile), nameof(HasPhoto), nameof(PhotoSize), nameof(AddPhotoText))]
    [NotifyCanExecuteChangedFor(nameof(RemovePhotoCommand))]
    public partial StoredPhoto? Photo { get; private set; }

    public string? PhotoFile => Photo?.File;

    public bool HasPhoto => Photo is not null;

    /// <summary>How much smaller the kept photo is than the camera's.</summary>
    public string? PhotoSize => Photo is null ? null : $"{Kilobytes(Photo.Bytes)} kept, {Kilobytes(Photo.OriginalBytes)} from the {(photos.UsesCamera ? "camera" : "file")}";

    public string AddPhotoText => (photos.UsesCamera, HasPhoto) switch
    {
        (true, false) => "Take photo",
        (true, true) => "Retake",
        (false, false) => "Choose photo",
        (false, true) => "Choose another",
    };

    /// <summary>Said where the camera is not used, so nobody looks for it.</summary>
    public string? PhotoHint => photos.UsesCamera ? null : "The camera is not available here. Choose a picture file instead.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CameraMessage), nameof(CameraAction))]
    public partial AccessState Camera { get; private set; }

    public string? CameraMessage => UserMessages.ForPhoto(Camera);

    public string? CameraAction => CameraMessage is null ? null : UserMessages.ActionFor(Camera);

    [ObservableProperty]
    public partial ParcelCondition Condition { get; set; }

    [ObservableProperty]
    public partial string Notes { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationMessage), nameof(LocationAction), nameof(CanSkipLocation))]
    [NotifyCanExecuteChangedFor(nameof(SaveWithoutLocationCommand))]
    public partial AccessState LocationAccess { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationMessage), nameof(LocationAction), nameof(CanSkipLocation))]
    [NotifyCanExecuteChangedFor(nameof(SaveWithoutLocationCommand))]
    public partial LocationProblem LocationProblem { get; private set; }

    public string? LocationMessage => UserMessages.ForLocation(LocationAccess) ?? UserMessages.ForLocation(LocationProblem);

    public string? LocationAction => LocationMessage is null ? null : UserMessages.ActionFor(LocationAccess) ?? "Try again";

    /// <summary>An intake without its place is offered only after the place could not be found.</summary>
    public bool CanSkipLocation => LocationMessage is not null && !IsSaved;

    /// <summary>Said beside the button: the page's own indicator is at the top, out of sight from here.</summary>
    [ObservableProperty]
    public partial bool IsLocating { get; private set; }

    /// <summary>The intake as it was saved. From then on the page only shows it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSaved), nameof(CanChange), nameof(CanScan), nameof(CanSkipLocation))]
    [NotifyCanExecuteChangedFor(nameof(ReceiveCommand), nameof(AddPhotoCommand), nameof(RemovePhotoCommand), nameof(SaveWithoutLocationCommand))]
    public partial Intake? Saved { get; private set; }

    public bool IsSaved => Saved is not null;

    public bool CanChange => HasShipment && !IsSaved;

    /// <summary>How the position was measured, for example "High accuracy, found in 2.1 s".</summary>
    [ObservableProperty]
    public partial string? Measurement { get; private set; }

    protected override IRelayCommand[] WaitingCommands =>
        [LoadCommand, ScanCommand, AddPhotoCommand, RemovePhotoCommand, ReceiveCommand, SaveWithoutLocationCommand, ChangeCameraAccessCommand, ChangeLocationAccessCommand];

    private bool CanWork => IsIdle && CanChange;

    private bool CanRemovePhoto => CanWork && HasPhoto;

    private bool CanSave => CanWork && CanSkipLocation;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Text(RouteParameters.TrackingNumber) is { } fromDetails)
        {
            IsScanNeeded = false;
            TrackingNumber = fromDetails;
        }

        if (query.TryGetValue(RouteParameters.ScannedValue, out var value) && value is string scanned)
        {
            TrackingNumber = scanned;
            Shipment = null;
        }

        LoadCommand.Execute(null);
    }

    /// <summary>Checks that the shipment exists. Nothing is received under a wrong number.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task LoadAsync() => TrackingNumber.Length == 0 || HasShipment
        ? Task.CompletedTask
        : RunAsync(async () => Shipment = await Data.GetShipmentAsync(TrackingNumber));

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ScanAsync() => NavigateAsync(() =>
        Navigation.GoToAsync(Routes.Scanner.With(RouteParameters.Purpose, nameof(ScanPurpose.Intake).ToLowerInvariant())));

    [RelayCommand(CanExecute = nameof(CanWork))]
    private Task AddPhotoAsync() => RunAsync(async () =>
    {
        if (photos.UsesCamera)
        {
            Camera = await device.RequestAsync<Permissions.Camera>();
            if (Camera != AccessState.Granted) return;
        }

        StoredPhoto? photo;
        try
        {
            photo = await photos.AddAsync();
        }
        catch (Exception unusable) when (unusable is IOException or COMException)
        {
            ErrorMessage = UserMessages.PhotoFailed;
            return;
        }

        // The old photo goes only when there is a new one: the user may close the camera without taking it.
        if (photo is null) return;
        var previous = Photo;
        Photo = photo;
        if (previous is not null) photos.Remove(previous.File);
    });

    [RelayCommand(CanExecute = nameof(CanRemovePhoto))]
    private void RemovePhoto()
    {
        var file = Photo!.File;
        Photo = null;
        photos.Remove(file);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ChangeCameraAccessAsync() => Camera == AccessState.DeniedPermanently
        ? GuardAsync(async () =>
        {
            if (await device.OpenSettingsAsync<Permissions.Camera>()) Camera = AccessState.Granted;
        })
        : AddPhotoAsync();

    /// <summary>"Mark received here": reads the position, and saves the intake with it.</summary>
    [RelayCommand(CanExecute = nameof(CanWork))]
    private Task ReceiveAsync() => RunAsync(async () =>
    {
        LocationProblem = LocationProblem.None;
        LocationAccess = await device.RequestAsync<Permissions.LocationWhenInUse>();
        if (LocationAccess != AccessState.Granted) return;

        IsLocating = true;
        LocationReading reading;
        try
        {
            reading = await location.ReadAsync();
        }
        finally
        {
            IsLocating = false;
        }

        LocationProblem = reading.Problem;
        if (reading.Position is null) return;
        await SaveAsync(reading.Position);
        Measurement = $"{location.Accuracy} accuracy, found in {reading.Time.TotalSeconds:F1} s";
    });

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveWithoutLocationAsync() => RunAsync(() => SaveAsync(null));

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ChangeLocationAccessAsync() => LocationAccess == AccessState.DeniedPermanently
        ? GuardAsync(async () =>
        {
            if (!await device.OpenSettingsAsync<Permissions.LocationWhenInUse>()) return;
            LocationAccess = AccessState.Granted;
            await ReceiveAsync();
        })
        : ReceiveAsync();

    [RelayCommand]
    private Task CloseAsync() => NavigateAsync(() => Navigation.LeaveAsync(Routes.Intake));

    private async Task SaveAsync(GeoPosition? position)
    {
        var intake = new Intake(
            TrackingNumber, DateTimeOffset.UtcNow, Condition, string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(), Photo?.File, position);
        await intakes.AddAsync(intake);
        Saved = intake;
    }

    private static string Kilobytes(long bytes) => bytes < 1_000_000 ? $"{bytes / 1000d:F0} KB" : $"{bytes / 1_000_000d:F1} MB";
}
