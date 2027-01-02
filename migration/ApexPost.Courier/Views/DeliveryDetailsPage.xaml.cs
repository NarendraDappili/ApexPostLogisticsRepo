using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Views;

public partial class DeliveryDetailsPage : ContentPage
{
    public DeliveryDetailsPage(DeliveryDetailsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
