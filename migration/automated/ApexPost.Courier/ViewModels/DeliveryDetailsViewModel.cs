using System.Windows.Input;
using ApexPost.Courier.Models;
using ApexPost.Courier.Services;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Controls;
using Microsoft.Maui;

namespace ApexPost.Courier.ViewModels
{
    public class DeliveryDetailsViewModel : BaseViewModel
    {
        public DeliveryDetailsViewModel(Delivery delivery)
        {
            Delivery = delivery;

            MarkDeliveredCommand = new Command(async () =>
            {
                Delivery.Status = "Delivered";
                OnPropertyChanged(nameof(Delivery));
                OnPropertyChanged(nameof(CanMarkDelivered));

                MessagingCenter.Send(this, Messages.DeliveryCompleted, Delivery.TrackingNumber);
                DependencyService.Get<IToastService>().Show($"{Delivery.TrackingNumber} marked as delivered");

                await Application.Current.MainPage.Navigation.PopAsync();
            });

            ShareCommand = new Command(async () =>
            {
                var summary =
                    $"Tracking number: {Delivery.TrackingNumber}\n" +
                    $"Recipient: {Delivery.RecipientName}\n" +
                    $"Address: {Delivery.Address}, {Delivery.City}\n" +
                    $"Status: {Delivery.Status}\n";

                await DependencyService.Get<IFileShareService>()
                    .ShareTextFileAsync($"{Delivery.TrackingNumber}.txt", summary);
            });
        }

        public Delivery Delivery { get; }

        public bool CanMarkDelivered => !Delivery.IsDelivered;

        public ICommand MarkDeliveredCommand { get; }

        public ICommand ShareCommand { get; }
    }
}
