using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class CsvImportPage : ContentPage
{
    public CsvImportPage(CsvImportViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        // It is not part of the page's tree, so it does not get the context from the page.
        BackArrow.BindingContext = viewModel;
    }

    /// <summary>The same rule as for the arrow in the title bar, for Android's own back button and gesture.</summary>
    protected override bool OnBackButtonPressed() => ((CsvImportViewModel)BindingContext).IsBusy || base.OnBackButtonPressed();
}
