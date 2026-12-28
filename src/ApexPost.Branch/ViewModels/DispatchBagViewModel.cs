using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The open bag: its parcels by city, the scanner to add more, and closing it.</summary>
public sealed partial class DispatchBagViewModel(IShipmentDataService data, INavigationService navigation, IDispatchBagStore bags)
    : ViewModelBase(data, navigation), IQueryAttributable
{
    [ObservableProperty]
    public partial IReadOnlyList<BagGroup> Groups { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems), nameof(CanScan))]
    [NotifyCanExecuteChangedFor(nameof(CloseBagCommand), nameof(ScanCommand))]
    public partial BagCount Count { get; private set; } = bags.Count;

    public bool HasItems => Count.Items > 0;

    public bool CanScan => !Count.IsFull;

    [ObservableProperty]
    public partial decimal WeightKg { get; private set; }

    /// <summary>What was scanned but not added, such as "2 duplicates and 1 unknown number rejected", or null.</summary>
    [ObservableProperty]
    public partial string? Rejected { get; private set; }

    /// <summary>What the scanner has just added, or null.</summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    /// <summary>The numbers come back from "scanner?purpose=bag". The parcels are in the bag already.</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.TryGetValue(RouteParameters.ScannedValue, out var value) && value is IReadOnlyCollection<string> added)
        {
            Notice = added.Count == 0 ? "Nothing was added." : $"{Quantity.Of(added.Count, "parcel")} added.";
        }

        Refresh();
    }

    /// <summary>Runs each time the page appears: the scanner may have changed the bag, and Settings the limit.</summary>
    [RelayCommand]
    private void Refresh()
    {
        Groups = BagGroup.ByCity(bags.Open);
        Count = bags.Count;
        WeightKg = bags.Open.WeightKg;
        Rejected = (bags.Open.DuplicatesRejected, bags.Open.UnknownRejected) switch
        {
            (0, 0) => null,
            (var duplicates, 0) => $"{Quantity.Of(duplicates, "duplicate")} rejected",
            (0, var unknown) => $"{Quantity.Of(unknown, "unknown number")} rejected",
            var (duplicates, unknown) => $"{Quantity.Of(duplicates, "duplicate")} and {Quantity.Of(unknown, "unknown number")} rejected",
        };
    }

    [RelayCommand(CanExecute = nameof(CanScan))]
    private Task ScanAsync() => NavigateAsync(() =>
    {
        Notice = null;
        return Navigation.GoToAsync(Routes.Scanner.With(RouteParameters.Purpose, nameof(ScanPurpose.Bag).ToLowerInvariant()));
    });

    /// <summary>Takes out a parcel that was scanned by mistake.</summary>
    [RelayCommand]
    private void Remove(BagItem item)
    {
        bags.Open.Remove(item);
        Notice = $"{item.TrackingNumber} removed.";
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(HasItems))]
    private Task CloseBagAsync() => NavigateAsync(async () =>
    {
        var question = $"The bag holds {Quantity.Of(Count.Items, "parcel")}. Nothing can be added once it is closed.";
        if (!await Navigation.ConfirmAsync("Close this bag?", question, "Close bag", "Cancel")) return;
        // The summary takes this page's place, so Back does not return to a bag that is closed.
        await Navigation.GoToAsync(Routes.Replace(Routes.BagSummary), RouteParameters.Bag, bags.Close());
    });
}
