using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>A closed bag. The whole <see cref="DispatchBag"/> comes with the route: there is no other place to read it from.</summary>
public sealed partial class BagSummaryViewModel(IShipmentDataService data, INavigationService navigation)
    : ViewModelBase(data, navigation), IQueryAttributable
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Groups), nameof(StartedAt), nameof(ClosedAt), nameof(Duration))]
    public partial DispatchBag? Bag { get; private set; }

    public IReadOnlyList<BagGroup> Groups => Bag is null ? [] : BagGroup.ByCity(Bag);

    public DateTime? StartedAt => Bag?.StartedAtUtc?.LocalDateTime;

    public DateTime? ClosedAt => Bag?.ClosedAtUtc?.LocalDateTime;

    /// <summary>From the first scan to the closing.</summary>
    public TimeSpan Duration => Bag is { StartedAtUtc: { } start, ClosedAtUtc: { } end } ? end - start : TimeSpan.Zero;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.TryGetValue(RouteParameters.Bag, out var value) && value is DispatchBag bag) Bag = bag;
    }

    [RelayCommand]
    private Task DoneAsync() => NavigateAsync(() => Navigation.LeaveAsync(Routes.BagSummary));

    [RelayCommand]
    private Task NewBagAsync() => NavigateAsync(() => Navigation.LeaveAsync(Routes.BagSummary, Routes.Replace(Routes.DispatchBag)));
}
