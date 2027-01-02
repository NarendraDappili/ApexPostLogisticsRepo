using ApexPost.Courier.Models;

namespace ApexPost.Courier.Navigation;

/// <summary>Moves between pages, so that a ViewModel never creates or touches a page.</summary>
public interface INavigationService
{
    Task OpenDeliveryAsync(Delivery delivery);

    Task GoBackAsync();
}
