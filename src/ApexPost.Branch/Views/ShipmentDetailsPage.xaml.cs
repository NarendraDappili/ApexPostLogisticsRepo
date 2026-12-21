using System.ComponentModel;
using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class ShipmentDetailsPage : ContentPage
{
    private readonly ShipmentOverviewView _overview = new();
    private readonly ScanHistoryView _history = new();
    private readonly ShipmentDetailsViewModel _viewModel;

    public ShipmentDetailsPage(ShipmentDetailsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        ShowChosenView();
        viewModel.PropertyChanged += OnViewModelChanged;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShipmentDetailsViewModel.IsHistoryShown)) ShowChosenView();
    }

    /// <summary>Visual only: the ViewModel says which view, and the host shows it. The other one keeps its state.</summary>
    private void ShowChosenView() => ContentHost.Content = _viewModel.IsHistoryShown ? _history : _overview;
}
