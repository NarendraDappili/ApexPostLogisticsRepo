namespace ApexPost.Branch.Views;

/// <summary>Stands in for a screen that does not exist yet, so the navigation can be tried.</summary>
public partial class PlaceholderPage : ContentPage
{
    public PlaceholderPage(string title, string route)
    {
        InitializeComponent();
        Title = title;
        Bar.ActiveRoute = route;
    }
}
