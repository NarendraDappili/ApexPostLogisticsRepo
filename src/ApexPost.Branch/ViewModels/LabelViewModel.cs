using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The label of one shipment: "label?trackingNumber=APX-12345678". It can be saved as a picture and printed.</summary>
public sealed partial class LabelViewModel(IShipmentDataService data, INavigationService navigation, IFileSaver files)
    : ViewModelBase(data, navigation), IQueryAttributable
{
    private string _trackingNumber = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShipment))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial Shipment? Shipment { get; private set; }

    public bool HasShipment => Shipment is not null;

    /// <summary>Takes a picture of the label on the screen. The page provides it.</summary>
    [ObservableProperty]
    public partial Func<Task<Stream?>>? TakePicture { get; set; }

    /// <summary>Where the picture was saved, or null.</summary>
    [ObservableProperty]
    public partial string? SavedMessage { get; private set; }

    protected override IRelayCommand[] WaitingCommands => [LoadCommand, SaveCommand];

    private bool CanSave => IsIdle && HasShipment;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.Text(RouteParameters.TrackingNumber) is { } trackingNumber) _trackingNumber = trackingNumber;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task LoadAsync() => RunAsync(async () => Shipment = await Data.GetShipmentAsync(_trackingNumber));

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveAsync(CancellationToken cancellationToken) => GuardAsync(async () =>
    {
        SavedMessage = null;
        if (TakePicture is null || await TakePicture() is not { } picture) return;
        await using (picture)
        {
            var result = await files.SaveAsync($"{_trackingNumber}.png", picture, cancellationToken);
            // Closing the dialog without saving is no error, and the user knows it.
            if (result.IsSuccessful) SavedMessage = $"Saved as {Path.GetFileName(result.FilePath)}.";
        }
    });
}
