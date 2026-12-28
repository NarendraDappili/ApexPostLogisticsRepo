using ApexPost.Branch.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Branch.ViewModels;

/// <summary>One row of the import page. Its state and message change while the import runs.</summary>
public sealed partial class ImportRow(CsvRow row) : ObservableObject
{
    public CsvRow Row { get; } = row;

    public string TrackingNumber => Row.TrackingNumber.Length > 0 ? Row.TrackingNumber : "No tracking number";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText))]
    public partial ImportState State { get; private set; } = row.Details is null ? ImportState.Invalid : ImportState.Ready;

    public string StateText => State == ImportState.Invalid ? "Not valid" : State.ToString();

    /// <summary>Why the row is not valid, or why the back end refused it; null otherwise.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; } = row.Problem;

    public void Become(ImportState state, string? message = null)
    {
        State = state;
        Message = message;
    }
}

/// <summary>The rows that can be imported, or those that cannot: one group of the preview.</summary>
public sealed class ImportGroup(string title, IEnumerable<ImportRow> rows) : List<ImportRow>(rows)
{
    public string Title { get; } = title;
}
