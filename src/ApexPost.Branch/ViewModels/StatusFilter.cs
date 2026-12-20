using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;

namespace ApexPost.Branch.ViewModels;

/// <summary>One filter chip above the list: a status, or null for all shipments.</summary>
public sealed class StatusFilter(ShipmentStatus? status) : ObservableObject
{
    private bool _isSelected;

    public ShipmentStatus? Status { get; } = status;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
