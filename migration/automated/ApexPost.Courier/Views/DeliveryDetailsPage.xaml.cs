using ApexPost.Courier.Models;
using ApexPost.Courier.ViewModels;
using Xamarin.Forms;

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
