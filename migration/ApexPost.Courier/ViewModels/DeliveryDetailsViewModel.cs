using ApexPost.Courier.Messages;
using ApexPost.Courier.Models;
using ApexPost.Courier.Navigation;
using ApexPost.Courier.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace ApexPost.Courier.ViewModels;

public sealed partial class DeliveryDetailsViewModel(
    IToastService toast,
    IFileShareService fileShare,
    INavigationService navigation,
    IMessenger messenger) : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MarkDeliveredCommand), nameof(ShareCommand))]
    public partial Delivery? Delivery { get; private set; }

    /// <summary>Shell passes the delivery that was tapped in the list.</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(Routes.DeliveryParameter, out var value)) Delivery = value as Delivery;
    }

    private bool CanMarkDelivered => Delivery is { IsDelivered: false };

    private bool CanShare => Delivery is not null;

    [RelayCommand(CanExecute = nameof(CanMarkDelivered))]
    private async Task MarkDeliveredAsync()
    {
        if (Delivery is not { } delivery) return;

        delivery.Status = Delivery.Delivered;
        MarkDeliveredCommand.NotifyCanExecuteChanged();

        messenger.Send(new DeliveryCompletedMessage(delivery.TrackingNumber));
        toast.Show($"{delivery.TrackingNumber} marked as delivered");
        await navigation.GoBackAsync();
    }

    [RelayCommand(CanExecute = nameof(CanShare))]
    private async Task ShareAsync()
    {
        if (Delivery is not { } delivery) return;

        var summary =
            $"Tracking number: {delivery.TrackingNumber}\n" +
            $"Recipient: {delivery.RecipientName}\n" +
            $"Address: {delivery.Address}, {delivery.City}\n" +
            $"Status: {delivery.Status}\n";

        await fileShare.ShareTextFileAsync($"{delivery.TrackingNumber}.txt", summary);
    }
}
