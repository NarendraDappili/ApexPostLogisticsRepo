using ApexPost.Branch.Models;

namespace ApexPost.Branch.Controls;

/// <summary>The live count of a dispatch bag, such as "3 of 20". Its colour warns when the bag is nearly full.</summary>
public partial class BagCounter : ContentView
{
    public static readonly BindableProperty CountProperty =
        BindableProperty.Create(nameof(Count), typeof(BagCount), typeof(BagCounter));

    public BagCounter()
    {
        InitializeComponent();
    }

    public BagCount? Count
    {
        get => (BagCount?)GetValue(CountProperty);
        set => SetValue(CountProperty, value);
    }
}
