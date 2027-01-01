using ApexPost.Courier.ViewModels;
using Xamarin.Forms;

namespace ApexPost.Courier.Views
{
    public partial class DeliveriesPage : ContentPage
    {
        private readonly DeliveriesViewModel _viewModel;

        public DeliveriesPage()
        {
            InitializeComponent();

            BindingContext = _viewModel = new DeliveriesViewModel();

            if (Device.RuntimePlatform == Device.iOS)
            {
                Padding = new Thickness(0, 20, 0, 0);
            }
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();

            _viewModel.StartClock();
            if (_viewModel.Deliveries.Count == 0)
            {
                _viewModel.LoadCommand.Execute(null);
            }
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            _viewModel.StopClock();
        }
    }
}
