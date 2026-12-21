using System.Globalization;
using System.Runtime.CompilerServices;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// What the create and the edit form share: the fields, their messages, and Save and Cancel. Save only checks that
/// the required fields are filled. Whether the values are right is for the API to say, next to each field.
/// </summary>
public abstract class ShipmentFormViewModel : ViewModelBase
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

    private string _recipientName = string.Empty;
    private string _recipientPhone = string.Empty;
    private string _recipientAddress = string.Empty;
    private string _city = string.Empty;
    private string _weight = string.Empty;
    private FieldErrors _errors = FieldErrors.None;

    protected ShipmentFormViewModel(IShipmentDataService data, Func<Task> close)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(close);
        SaveCommand = CreateCommand(SaveAsync, () => IsFilled);
        CancelCommand = CreateNavigationCommand(close);
    }

    public AsyncRelayCommand SaveCommand { get; }

    public AsyncRelayCommand CancelCommand { get; }

    public string RecipientName
    {
        get => _recipientName;
        set => SetField(ref _recipientName, value, ApiFields.RecipientName);
    }

    public string RecipientPhone
    {
        get => _recipientPhone;
        set => SetField(ref _recipientPhone, value, ApiFields.RecipientPhone);
    }

    public string RecipientAddress
    {
        get => _recipientAddress;
        set => SetField(ref _recipientAddress, value, ApiFields.RecipientAddress);
    }

    public string City
    {
        get => _city;
        set
        {
            SetField(ref _city, value, ApiFields.City);
            OnPropertyChanged(nameof(Branch));
        }
    }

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
    public string Weight
    {
        get => _weight;
        set => SetField(ref _weight, value, ApiFields.WeightKg);
    }

    public FieldErrors Errors
    {
        get => _errors;
        private set => SetProperty(ref _errors, value);
    }

    /// <summary>Every required field has some text.</summary>
    protected virtual bool IsFilled =>
        !string.IsNullOrWhiteSpace(RecipientName)
        && !string.IsNullOrWhiteSpace(RecipientPhone)
        && !string.IsNullOrWhiteSpace(RecipientAddress)
        && !string.IsNullOrWhiteSpace(City)
        && !string.IsNullOrWhiteSpace(Weight);

    protected abstract Task SaveAsync();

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

    /// <summary>Stores a field's text; its old message goes, because the user is correcting it.</summary>
    protected void SetField(ref string field, string? value, string apiName, [CallerMemberName] string? propertyName = null)
    {
        if (!SetProperty(ref field, value ?? string.Empty, propertyName)) return;
        Errors = Errors.Without(apiName);
        RefreshCommands();
    }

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
