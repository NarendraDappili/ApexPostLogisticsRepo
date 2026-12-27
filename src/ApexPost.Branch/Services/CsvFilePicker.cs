namespace ApexPost.Branch.Services;

public sealed class CsvFilePicker : ICsvFilePicker
{
    // Windows filters by the ending of the name, Android by the type. Android has no single type for CSV: the last one
    // is what many devices with an Excel app report.
    private static readonly FilePickerFileType CsvFiles = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.WinUI] = new[] { ".csv" },
        [DevicePlatform.Android] = new[] { "text/csv", "text/comma-separated-values", "application/csv", "application/vnd.ms-excel" },
    });

    public async Task<PickedFile?> PickAsync()
    {
        var file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Choose a CSV file", FileTypes = CsvFiles });
        if (file is null) return null;

        await using var stream = await file.OpenReadAsync();
        // One byte more than allowed is enough to see that the file is too large.
        var content = new byte[ShipmentCsv.MaxBytes + 1];
        var length = await stream.ReadAtLeastAsync(content, content.Length, throwOnEndOfStream: false);
        return new PickedFile(file.FileName, content[..length]);
    }
}
