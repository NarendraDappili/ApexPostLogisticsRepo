using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The shipments list. The back end searches, filters and pages; the ViewModel only remembers what was asked for, and
/// asks again each time the page appears, so the list is up to date after a shipment was changed.
/// </summary>
public sealed partial class ShipmentsViewModel : ViewModelBase, IQueryAttributable
{
    private const string TrackingNumberPrefix = "APX-";
    private string? _city;

    public ShipmentsViewModel(IShipmentDataService data, INavigationService navigation)
        : base(data, navigation)
    {
        Filters = (StatusFilter[])[new StatusFilter(null) { IsSelected = true }, .. Enum.GetValues<ShipmentStatus>().Select(status => new StatusFilter(status))];
    }

    public ObservableCollection<Shipment> Shipments { get; } = [];

    public IReadOnlyList<StatusFilter> Filters { get; }

    /// <summary>A city to filter by, or a tracking number to open. Used when the user searches, not while typing.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>The row the user tapped. It is cleared as its details open, so the same row can be tapped again.</summary>
    [ObservableProperty]
    public partial Shipment? SelectedShipment { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand), nameof(PreviousPageCommand))]
    public partial int Page { get; private set; } = 1;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int TotalPages { get; private set; } = 1;

    /// <summary>For example "34 shipments · page 1 of 2".</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <summary>What an empty list says. Nothing before the first answer and after an error, when "none found" would be wrong.</summary>
    [ObservableProperty]
    public partial string EmptyMessage { get; private set; } = string.Empty;

    protected override IRelayCommand[] WaitingCommands => [LoadCommand, SearchCommand, FilterCommand, NextPageCommand, PreviousPageCommand];

    private bool HasNextPage => IsIdle && Page < TotalPages;

    private bool HasPreviousPage => IsIdle && Page > 1;

    /// <summary>
    /// The route's status, such as "//shipments?status=Failed" from a dashboard card, starts the list again with that
    /// filter. Without one the list stays as the user left it.
    /// </summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Text(RouteParameters.Status) is not { } status) return;

        Select(Enum.TryParse<ShipmentStatus>(status, out var one) ? one : null);
        SearchText = string.Empty;
        _city = null;
        Page = 1;
        // Shell applies what is left here again when the user comes back from the details, and would undo a new filter.
        query.Clear();
    }

    /// <summary>The list has no form to mark: a refused filter, such as a city that is too long, is named in the banner.</summary>
    protected override void ShowFieldErrors(IReadOnlyDictionary<string, string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.TryGetValue(ApiFields.City, out var message)) ErrorMessage = UserMessages.ForField(message, ApiFields.City, "City");
    }

    private void Select(ShipmentStatus? status)
    {
        foreach (var filter in Filters) filter.IsSelected = filter.Status == status;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task LoadAsync() => RunAsync(() => LoadPageAsync(Page));

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task SearchAsync() => RunAsync(FindAsync);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task FilterAsync(StatusFilter filter) => RunAsync(() =>
    {
        Select(filter.Status);
        return LoadPageAsync(1);
    });

    [RelayCommand(CanExecute = nameof(HasNextPage))]
    private Task NextPageAsync() => RunAsync(() => LoadPageAsync(Page + 1));

    [RelayCommand(CanExecute = nameof(HasPreviousPage))]
    private Task PreviousPageAsync() => RunAsync(() => LoadPageAsync(Page - 1));

    // These two only move to another page, so they work while the list is still loading.
    [RelayCommand]
    private Task OpenAsync() => NavigateAsync(OpenSelectedAsync);

    [RelayCommand]
    private Task NewShipmentAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.Absolute(Routes.NewShipment)));

    private async Task FindAsync()
    {
        // A cleared Entry can give null instead of an empty text.
        var text = SearchText?.Trim() ?? string.Empty;
        if (text.StartsWith(TrackingNumberPrefix, StringComparison.OrdinalIgnoreCase))
        {
            // The API has no search by tracking number, but it does give one shipment by its number.
            var shipment = await Data.GetShipmentAsync(text.ToUpperInvariant());
            // The list behind the details still has its old filter, so the box shows that filter again.
            SearchText = _city ?? string.Empty;
            await OpenDetailsAsync(shipment);
            return;
        }

        _city = text.Length == 0 ? null : text;
        await LoadPageAsync(1);
    }

    private async Task LoadPageAsync(int page)
    {
        var query = new ShipmentQuery(page, Status: Filters.First(filter => filter.IsSelected).Status, City: _city);
        ShipmentPage result;
        try
        {
            result = await Data.GetShipmentsAsync(query);
            // The last shipment of the last page was deleted: show the page that is now the last one.
            if (result.Items.Count == 0 && page > 1 && result.TotalPages > 0)
            {
                result = await Data.GetShipmentsAsync(query with { Page = result.TotalPages });
            }
        }
        catch (DataServiceException)
        {
            // The old rows may not match the filter any more. The base class shows the message and "Try again".
            Shipments.Clear();
            Summary = string.Empty;
            EmptyMessage = string.Empty;
            throw;
        }

        // Before the rows change: the list shows its empty view as soon as it has no rows.
        EmptyMessage = "No shipments match. Try another status or city.";
        Shipments.Clear();
        foreach (var shipment in result.Items) Shipments.Add(shipment);
        Page = result.Items.Count == 0 ? 1 : result.Page;
        TotalPages = Math.Max(1, result.TotalPages);
        Summary = $"{result.TotalCount} {(result.TotalCount == 1 ? "shipment" : "shipments")} · page {Page} of {TotalPages}";
    }

    private async Task OpenSelectedAsync()
    {
        if (SelectedShipment is not { } shipment) return;
        SelectedShipment = null;
        await OpenDetailsAsync(shipment);
    }

    private Task OpenDetailsAsync(Shipment shipment) =>
        Navigation.GoToAsync(Routes.ShipmentDetails.With(RouteParameters.TrackingNumber, shipment.TrackingNumber));
}
