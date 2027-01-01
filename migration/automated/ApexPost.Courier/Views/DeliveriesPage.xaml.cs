using ApexPost.Courier.ViewModels;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Controls;
using Microsoft.Maui;

namespace ApexPost.Courier.Views
{
    public partial class DeliveriesPage : ContentPage
    {
        private readonly DeliveriesViewModel _viewModel;

        public DeliveriesPage()
        {
            InitializeComponent();

            BindingContext = _viewModel = new DeliveriesViewModel();

            // TODO Xamarin.Forms.Device.RuntimePlatform is no longer supported. Use Microsoft.Maui.Devices.DeviceInfo.Platform instead. For more details see https://learn.microsoft.com/en-us/dotnet/maui/migration/forms-projects#device-changes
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
