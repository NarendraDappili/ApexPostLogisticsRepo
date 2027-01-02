using ApexPost.Courier.Models;

namespace ApexPost.Courier.Navigation;

public sealed class ShellNavigationService : INavigationService
{
    public Task OpenDeliveryAsync(Delivery delivery) =>
        Shell.Current.GoToAsync(Routes.DeliveryDetails, new ShellNavigationQueryParameters { [Routes.DeliveryParameter] = delivery });

    public Task GoBackAsync() => Shell.Current.GoToAsync("..");
}
