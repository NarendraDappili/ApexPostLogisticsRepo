using System.Collections.ObjectModel;
using ApexPost.Courier.Messages;
using ApexPost.Courier.Models;
using ApexPost.Courier.Navigation;
using ApexPost.Courier.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace ApexPost.Courier.ViewModels;

public sealed partial class DeliveriesViewModel : ObservableObject, IRecipient<DeliveryCompletedMessage>
{
    private readonly IDeliveryStore _store;
    private readonly INavigationService _navigation;
    private readonly IMessenger _messenger;
    private readonly IConnectivity _connectivity;
    private readonly IDispatcherTimer _clock;

    public DeliveriesViewModel(
        IDeliveryStore store,
        IDeviceInfoService deviceInfo,
        INavigationService navigation,
        IMessenger messenger,
        IConnectivity connectivity,
        IDispatcher dispatcher)
    {
        _store = store;
        _navigation = navigation;
        _messenger = messenger;
        _connectivity = connectivity;
        DeviceDescription = deviceInfo.GetDeviceDescription();

        _clock = dispatcher.CreateTimer();
        _clock.Interval = TimeSpan.FromSeconds(1);
        _clock.Tick += (_, _) => UpdateClock();
    }

    public ObservableCollection<Delivery> Deliveries { get; } = [];

    public string DeviceDescription { get; }

    public string RemainingText => $"{Deliveries.Count(delivery => !delivery.IsDelivered)} of {Deliveries.Count} still to deliver";

    [ObservableProperty]
    public partial string ClockText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ConnectionText { get; private set; } = string.Empty;

    /// <summary>The deliveries are loading. The page shows its ActivityIndicator.</summary>
    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    /// <summary>The list was pulled down. RefreshView sets it; loading clears it.</summary>
    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    /// <summary>The page is on screen: run the clock, follow the connection, and load the list the first time.</summary>
    public async Task ActivateAsync()
    {
        // Back from the details page, or never there: no message can come now.
        _messenger.UnregisterAll(this);

        UpdateClock();
        _clock.Start();
        _connectivity.ConnectivityChanged += OnConnectivityChanged;
        UpdateConnection();

        if (Deliveries.Count == 0) await LoadAsync();
    }

    /// <summary>The page is no longer on screen: nothing may keep this ViewModel alive.</summary>
    public void Deactivate()
    {
        _clock.Stop();
        _connectivity.ConnectivityChanged -= OnConnectivityChanged;
    }

    /// <summary>The details page marked the delivery. It is the same object as in the list, so its row is up to date.</summary>
    public void Receive(DeliveryCompletedMessage message) => OnPropertyChanged(nameof(RemainingText));

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (IsBusy)
        {
            IsRefreshing = false;
            return;
        }

        IsBusy = true;
        try
        {
            var deliveries = await _store.LoadTodayAsync();
            Deliveries.Clear();
            foreach (var delivery in deliveries.OrderBy(delivery => delivery.DueBy)) Deliveries.Add(delivery);
            OnPropertyChanged(nameof(RemainingText));
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task OpenDeliveryAsync(Delivery delivery)
    {
        // Messages come from the details page only, so this ViewModel listens just while that page is open.
        _messenger.UnregisterAll(this);
        _messenger.Register(this);
        await _navigation.OpenDeliveryAsync(delivery);
    }

    private void UpdateClock() => ClockText = DateTime.Now.ToString("HH:mm:ss");

    // The event can come on any thread.
    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e) => MainThread.BeginInvokeOnMainThread(UpdateConnection);

    private void UpdateConnection() => ConnectionText = _connectivity.NetworkAccess == NetworkAccess.Internet ? "Online" : "Offline";
}
