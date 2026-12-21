using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The shipments list. The back end searches, filters and pages; the ViewModel only remembers what was asked for, and
/// asks again each time the page appears, so the list is up to date after a shipment was changed.
/// </summary>
public sealed class ShipmentsViewModel : ViewModelBase
{
    private const string TrackingNumberPrefix = "APX-";
    private readonly Func<Shipment, Task> _openDetails;
    private string _searchText = string.Empty;
    private string? _city;
    private Shipment? _selectedShipment;
    private string _summary = string.Empty;
    private string _emptyMessage = string.Empty;
    private int _page = 1;
    private int _totalPages = 1;

    /// <param name="data">The back end.</param>
    /// <param name="openDetails">Opens the details page of a shipment.</param>
    /// <param name="openNewShipment">Opens the form for a new shipment.</param>
    public ShipmentsViewModel(IShipmentDataService data, Func<Shipment, Task> openDetails, Func<Task> openNewShipment)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(openDetails);
        ArgumentNullException.ThrowIfNull(openNewShipment);
        _openDetails = openDetails;

        Filters = (StatusFilter[])[new StatusFilter(null) { IsSelected = true }, .. Enum.GetValues<ShipmentStatus>().Select(status => new StatusFilter(status))];

        LoadCommand = CreateCommand(() => LoadAsync(Page));
        SearchCommand = CreateCommand(SearchAsync);
        FilterCommand = CreateCommand<StatusFilter>(filter =>
        {
            Select(filter.Status);
            return LoadAsync(1);
        });
        NextPageCommand = CreateCommand(() => LoadAsync(Page + 1), () => Page < TotalPages);
        PreviousPageCommand = CreateCommand(() => LoadAsync(Page - 1), () => Page > 1);
        OpenCommand = CreateMoveCommand(_ => OpenSelectedAsync());
        NewShipmentCommand = CreateMoveCommand(_ => openNewShipment());
    }

    public ObservableCollection<Shipment> Shipments { get; } = [];

    public IReadOnlyList<StatusFilter> Filters { get; }

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand SearchCommand { get; }

    public AsyncRelayCommand FilterCommand { get; }

    public AsyncRelayCommand NextPageCommand { get; }

    public AsyncRelayCommand PreviousPageCommand { get; }

    public AsyncRelayCommand OpenCommand { get; }

    public AsyncRelayCommand NewShipmentCommand { get; }

    /// <summary>A city to filter by, or a tracking number to open. Used when the user searches, not while typing.</summary>
    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value ?? string.Empty);
    }

    /// <summary>The row the user tapped. It is cleared as its details open, so the same row can be tapped again.</summary>
    public Shipment? SelectedShipment
    {
        get => _selectedShipment;
        set => SetProperty(ref _selectedShipment, value);
    }

    public int Page
    {
        get => _page;
        private set => SetProperty(ref _page, value);
    }

    public int TotalPages
    {
        get => _totalPages;
        private set => SetProperty(ref _totalPages, value);
    }

    /// <summary>For example "34 shipments · page 1 of 2".</summary>
    public string Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    /// <summary>What an empty list says. Nothing before the first answer and after an error, when "none found" would be wrong.</summary>
    public string EmptyMessage
    {
        get => _emptyMessage;
        private set => SetProperty(ref _emptyMessage, value);
    }

    /// <summary>Shows one status, or all, from the first page: the dashboard calls it just before it opens the list.</summary>
    public void ShowOnly(ShipmentStatus? status)
    {
        Select(status);
        SearchText = string.Empty;
        _city = null;
        Page = 1;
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

    private async Task SearchAsync()
    {
        var text = SearchText.Trim();
        if (text.StartsWith(TrackingNumberPrefix, StringComparison.OrdinalIgnoreCase))
        {
            // The API has no search by tracking number, but it does give one shipment by its number.
            var shipment = await Data.GetShipmentAsync(text.ToUpperInvariant());
            // The list behind the details still has its old filter, so the box shows that filter again.
            SearchText = _city ?? string.Empty;
            await _openDetails(shipment);
            return;
        }

        _city = text.Length == 0 ? null : text;
        await LoadAsync(1);
    }

    private async Task LoadAsync(int page)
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
        await _openDetails(shipment);
    }
}
