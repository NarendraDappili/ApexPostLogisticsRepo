using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Acr.UserDialogs;
using ApexPost.Courier.Models;
using ApexPost.Courier.Services;
using ApexPost.Courier.Views;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Controls;
using Microsoft.Maui;
using Microsoft.Maui.Networking;

namespace ApexPost.Courier.ViewModels
{
    public class DeliveriesViewModel : BaseViewModel
    {
        private string _clockText;
        private string _connectionText;
        private bool _timerRunning;

        public DeliveriesViewModel()
        {
            DeviceDescription = DependencyService.Get<IDeviceInfoService>().GetDeviceDescription();

            LoadCommand = new Command(async () => await LoadAsync());
            OpenDeliveryCommand = new Command<Delivery>(async delivery =>
            {
                if (delivery == null)
                {
                    return;
                }

                await Application.Current.MainPage.Navigation.PushAsync(new DeliveryDetailsPage(delivery));
            });

            MessagingCenter.Subscribe<DeliveryDetailsViewModel, string>(this, Messages.DeliveryCompleted, (sender, trackingNumber) =>
            {
                var delivery = Deliveries.FirstOrDefault(d => d.TrackingNumber == trackingNumber);
                if (delivery == null)
                {
                    return;
                }

                // Delivery does not raise PropertyChanged, so replace the item to refresh the row.
                var index = Deliveries.IndexOf(delivery);
                delivery.Status = "Delivered";
                Deliveries[index] = delivery;
                OnPropertyChanged(nameof(RemainingText));
            });

            Connectivity.ConnectivityChanged += (s, e) => UpdateConnectionText();
            UpdateConnectionText();
        }

        public ObservableCollection<Delivery> Deliveries { get; } = new ObservableCollection<Delivery>();

        public ICommand LoadCommand { get; }

        public ICommand OpenDeliveryCommand { get; }

        public string DeviceDescription { get; }

        public string RemainingText => $"{Deliveries.Count(d => !d.IsDelivered)} of {Deliveries.Count} still to deliver";

        public string ClockText
        {
            get => _clockText;
            set => SetProperty(ref _clockText, value);
        }

        public string ConnectionText
        {
            get => _connectionText;
            set => SetProperty(ref _connectionText, value);
        }

        public void StartClock()
        {
            if (_timerRunning)
            {
                return;
            }

            _timerRunning = true;
            // TODO Xamarin.Forms.Device.StartTimer is no longer supported. Use Microsoft.Maui.Dispatching.DispatcherExtensions.StartTimer instead. For more details see https://learn.microsoft.com/en-us/dotnet/maui/migration/forms-projects#device-changes
            Device.StartTimer(TimeSpan.FromSeconds(1), () =>
            {
                Device.BeginInvokeOnMainThread(() => ClockText = DateTime.Now.ToString("HH:mm:ss"));
                return _timerRunning;
            });
        }

        public void StopClock()
        {
            _timerRunning = false;
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            if (IsBusy)
            {
                return;
            }

            IsBusy = true;
            UserDialogs.Instance.ShowLoading("Loading today's deliveries...");
            try
            {
                var items = await DeliveryStore.LoadTodayAsync();
                Device.BeginInvokeOnMainThread(() =>
                {
                    Deliveries.Clear();
                    foreach (var item in items.OrderBy(d => d.DueBy))
                    {
                        Deliveries.Add(item);
                    }

                    OnPropertyChanged(nameof(RemainingText));
                });
            }
            finally
            {
                UserDialogs.Instance.HideLoading();
                IsBusy = false;
            }
        }

        private void UpdateConnectionText()
        {
            ConnectionText = Connectivity.NetworkAccess == NetworkAccess.Internet ? "Online" : "Offline";
        }
    }
}
