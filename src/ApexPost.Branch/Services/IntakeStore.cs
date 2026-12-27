using System.Text.Json;
using System.Text.Json.Serialization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>Keeps the intakes in one JSON file in the app's folder, and clears away the photos that are not needed.</summary>
public sealed partial class IntakeStore(IPhotoService photos) : IIntakeStore
{
    // Decision D2: the record stays, but after this time its photo is deleted.
    private static readonly TimeSpan KeepPhotos = TimeSpan.FromDays(30);
    private static readonly string FilePath = Path.Combine(FileSystem.AppDataDirectory, "intakes.json");

    // One at a time, so that two pages never write the file together.
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<Intake>? _intakes;

    public async Task<IReadOnlyList<Intake>> GetAsync(string trackingNumber) =>
        (await ReadAsync()).Where(intake => intake.TrackingNumber == trackingNumber).OrderByDescending(intake => intake.ReceivedAtUtc).ToList();

    public async Task<IReadOnlyList<Intake>> GetAsync(DateOnly day) =>
        (await ReadAsync()).Where(intake => DateOnly.FromDateTime(intake.ReceivedAtUtc.LocalDateTime) == day).OrderBy(intake => intake.ReceivedAtUtc).ToList();

    public async Task AddAsync(Intake intake)
    {
        ArgumentNullException.ThrowIfNull(intake);
        await _gate.WaitAsync();
        try
        {
            List<Intake> intakes = [.. await LoadAsync(), intake];
            // A new file first, which then takes the old one's place: if the app stops halfway, the old one is still whole.
            var draft = FilePath + ".new";
            await using (var file = File.Create(draft))
            {
                await JsonSerializer.SerializeAsync(file, intakes, IntakeJson.Default.ListIntake);
            }

            File.Move(draft, FilePath, overwrite: true);
            _intakes = intakes;

            // Also deletes the photos that were taken but never saved with an intake.
            var oldest = DateTimeOffset.UtcNow - KeepPhotos;
            photos.KeepOnly(intakes.Where(kept => kept.PhotoFile is not null && kept.ReceivedAtUtc >= oldest).Select(kept => kept.PhotoFile!).ToHashSet());
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The list itself never changes: AddAsync replaces it with a new one.</summary>
    private async Task<List<Intake>> ReadAsync()
    {
        await _gate.WaitAsync();
        try
        {
            return await LoadAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<Intake>> LoadAsync()
    {
        if (_intakes is not null) return _intakes;
        if (!File.Exists(FilePath)) return _intakes = [];
        try
        {
            await using var file = File.OpenRead(FilePath);
            return _intakes = await JsonSerializer.DeserializeAsync(file, IntakeJson.Default.ListIntake) ?? [];
        }
        catch (JsonException)
        {
            // Put aside and not deleted: a person may still read it, and the shipments keep working without it.
            File.Move(FilePath, FilePath + ".unreadable", overwrite: true);
            return _intakes = [];
        }
    }

    [JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
    [JsonSerializable(typeof(List<Intake>))]
    private sealed partial class IntakeJson : JsonSerializerContext;
}
