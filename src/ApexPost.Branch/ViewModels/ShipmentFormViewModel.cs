using System.Globalization;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// What the create and the edit form share: the fields, their messages, and Save and Cancel. Save only checks that
/// the required fields are filled. Whether the values are right is for the API to say, next to each field.
/// </summary>
public abstract partial class ShipmentFormViewModel : ViewModelBase
{
    private static readonly Dictionary<string, string> Labels = new()
    {
        [ApiFields.TrackingNumber] = "Tracking number",
        [ApiFields.RecipientName] = "Name",
        [ApiFields.RecipientPhone] = "Phone",
        [ApiFields.RecipientAddress] = "Address",
        [ApiFields.City] = "City",
        [ApiFields.WeightKg] = "Weight",
        [ApiFields.Status] = "Status",
    };

    private readonly Func<Task> _close;

    protected ShipmentFormViewModel(IShipmentDataService data, Func<Task> close)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(close);
        _close = close;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientPhone { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientAddress { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyPropertyChangedFor(nameof(Branch))]
    public partial string City { get; set; } = string.Empty;

    /// <summary>The cities the Branch picker offers.</summary>
    public IReadOnlyList<string> Branches { get; } = BranchCities.All;

    /// <summary>
    /// The branch of the city in the form, so the picker shows it when the city is typed or loaded. Picking a branch
    /// puts its city into City; the picker has no value of its own, and the API judges the city, not the branch.
    /// </summary>
    public string? Branch
    {
        get => BranchCities.Of(City);
        set
        {
            // The picker sends null when its selection is cleared because a city without a branch was typed.
            if (value is not null && !string.Equals(value, BranchCities.Of(City), StringComparison.Ordinal)) City = value;
        }
    }

    /// <summary>The weight as typed. It becomes a number when the form is saved.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string Weight { get; set; } = string.Empty;

    [ObservableProperty]
    public partial FieldErrors Errors { get; private set; } = FieldErrors.None;

    /// <summary>Every required field has some text.</summary>
    protected virtual bool IsFilled =>
        !string.IsNullOrWhiteSpace(RecipientName)
        && !string.IsNullOrWhiteSpace(RecipientPhone)
        && !string.IsNullOrWhiteSpace(RecipientAddress)
        && !string.IsNullOrWhiteSpace(City)
        && !string.IsNullOrWhiteSpace(Weight);

    protected override IRelayCommand[] WaitingCommands => [SaveCommand, CancelCommand];

    private bool CanSave => IsIdle && IsFilled;

    /// <summary>Sends the form to the back end and then leaves it.</summary>
    protected abstract Task SaveShipmentAsync();

    // Not concurrent (the Toolkit's default, written out because it matters here): a double tap cannot create two shipments.
    [RelayCommand(CanExecute = nameof(CanSave), AllowConcurrentExecutions = false)]
    private Task SaveAsync() => RunAsync(SaveShipmentAsync);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task CancelAsync() => NavigateAsync(_close);

    // The user is correcting the field, so its old message goes.
    partial void OnRecipientNameChanged(string value) => ClearError(ApiFields.RecipientName);

    partial void OnRecipientPhoneChanged(string value) => ClearError(ApiFields.RecipientPhone);

    partial void OnRecipientAddressChanged(string value) => ClearError(ApiFields.RecipientAddress);

    partial void OnCityChanged(string value) => ClearError(ApiFields.City);

    partial void OnWeightChanged(string value) => ClearError(ApiFields.WeightKg);

    /// <summary>Puts a shipment's values, or nothing for a new one, into the fields.</summary>
    protected void Fill(Shipment? shipment)
    {
        RecipientName = shipment?.RecipientName ?? string.Empty;
        RecipientPhone = shipment?.RecipientPhone ?? string.Empty;
        RecipientAddress = shipment?.RecipientAddress ?? string.Empty;
        City = shipment?.City ?? string.Empty;
        Weight = shipment?.WeightKg.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty;
        Errors = FieldErrors.None;
    }

    /// <summary>
    /// The fields as the API wants them. The only check here is the one the API cannot make: a weight that is not a
    /// number cannot be sent at all. Both 2.5 and 2,5 are understood.
    /// </summary>
    protected ShipmentDetails ReadDetails()
    {
        if (!decimal.TryParse(Weight.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var weight))
        {
            throw new DataServiceException(DataServiceError.Invalid, fieldErrors: new Dictionary<string, string>
            {
                [ApiFields.WeightKg] = "weightKg must be a number, for example 2.5.",
            });
        }

        return new ShipmentDetails(RecipientName.Trim(), RecipientPhone.Trim(), RecipientAddress.Trim(), City.Trim(), weight);
    }

    /// <summary>Removes one field's message.</summary>
    protected void ClearError(string apiName) => Errors = Errors.Without(apiName);

    protected override void ShowFieldErrors(IReadOnlyDictionary<string, string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        Errors = new FieldErrors(errors.Select(error => new KeyValuePair<string, string>(
            error.Key,
            UserMessages.ForField(error.Value, error.Key, Labels.GetValueOrDefault(error.Key, error.Key)))));
    }

    protected override void ClearErrors()
    {
        base.ClearErrors();
        Errors = FieldErrors.None;
    }
}
