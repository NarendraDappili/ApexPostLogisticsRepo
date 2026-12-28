using ApexPost.Branch.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Branch.ViewModels;

/// <summary>One filter chip above the list: a status, or null for all shipments.</summary>
public sealed partial class StatusFilter(ShipmentStatus? status) : ObservableObject
{
    public ShipmentStatus? Status { get; } = status;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
