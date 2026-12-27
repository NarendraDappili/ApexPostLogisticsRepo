using ApexPost.Branch.Models;

namespace ApexPost.Branch.Controls;

/// <summary>What was recorded when a parcel was received at the counter.</summary>
public partial class IntakeCard : ContentView
{
    public static readonly BindableProperty IntakeProperty =
        BindableProperty.Create(nameof(Intake), typeof(Intake), typeof(IntakeCard));

    public IntakeCard()
    {
        InitializeComponent();
    }

    public Intake? Intake
    {
        get => (Intake?)GetValue(IntakeProperty);
        set => SetValue(IntakeProperty, value);
    }
}
