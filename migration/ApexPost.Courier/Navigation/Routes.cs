using ApexPost.Courier.Views;

namespace ApexPost.Courier.Navigation;

public static class Routes
{
    public const string Deliveries = "deliveries";
    public const string DeliveryDetails = "delivery-details";

    /// <summary>The name under which the details page receives its delivery.</summary>
    public const string DeliveryParameter = "delivery";

    /// <summary>The list page is in AppShell.xaml; the details page opens on top of it.</summary>
    public static void Register() => Routing.RegisterRoute(DeliveryDetails, typeof(DeliveryDetailsPage));
}
