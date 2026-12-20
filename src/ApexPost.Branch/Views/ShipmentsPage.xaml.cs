using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class ShipmentsPage : ContentPage
{
    public ShipmentsPage(ShipmentsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    /// <summary>A phone's keyboard would otherwise stay open over the results. The search itself is the ReturnCommand.</summary>
    private async void OnSearchCompleted(object? sender, EventArgs e) => await ((Entry)sender!).HideSoftInputAsync(CancellationToken.None);
}
