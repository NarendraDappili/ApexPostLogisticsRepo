using ApexPost.Courier.Models;
using ApexPost.Courier.ViewModels;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Controls;
using Microsoft.Maui;

namespace ApexPost.Courier.Views
{
    public partial class DeliveryDetailsPage : ContentPage
    {
        public DeliveryDetailsPage(Delivery delivery)
        {
            InitializeComponent();
            BindingContext = new DeliveryDetailsViewModel(delivery);
        }
    }
}
