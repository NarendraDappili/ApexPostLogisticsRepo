using ApexPost.Domain.Entities;
using ApexPost.Domain.Enums;
using ApexPost.Domain.ValueObjects;

namespace ApexPost.UnitTests.Domain.Entities;

public sealed class IntakeTests
{
    private static readonly DateTimeOffset Captured = new(2026, 11, 2, 8, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_ValidValues_TrimsNotesAndKeepsTimesInUtc()
    {
        var local = Captured.ToOffset(TimeSpan.FromHours(5.5));

        var intake = Create(notes: "  One corner is dented. ", latitude: 51.5, longitude: -0.12, accuracy: 12.5, captured: local);

        Assert.Equal(("One corner is dented.", 51.5, -0.12, 12.5), (intake.Notes, intake.Latitude, intake.Longitude, intake.AccuracyMeters));
        Assert.Equal((Captured, TimeSpan.Zero), (intake.CapturedAtUtc, intake.CapturedAtUtc.Offset));
    }

    [Fact]
    public void Constructor_BlankNotesAndNoPosition_StoresNulls()
    {
        var intake = Create(notes: "   ");

        Assert.Null(intake.Notes);
        Assert.Null(intake.Latitude);
        Assert.Null(intake.Longitude);
        Assert.Null(intake.AccuracyMeters);
    }

    [Theory]
    [InlineData(-90, -180, 0)]
    [InlineData(90, 180, 5000)]
    public void Constructor_PositionOnTheLimit_IsAccepted(double latitude, double longitude, double accuracy)
    {
        var intake = Create(latitude: latitude, longitude: longitude, accuracy: accuracy);

        Assert.Equal((latitude, longitude, accuracy), (intake.Latitude, intake.Longitude, intake.AccuracyMeters));
    }

    [Theory]
    [InlineData(90.1, 0d, null, "latitude")]
    [InlineData(-90.1, 0d, null, "latitude")]
    [InlineData(double.NaN, 0d, null, "latitude")]
    [InlineData(0d, 180.1, null, "longitude")]
    [InlineData(0d, -180.1, null, "longitude")]
    [InlineData(null, 10d, null, "latitude")]
    [InlineData(10d, null, null, "longitude")]
    [InlineData(null, null, 5d, "accuracyMeters")]
    [InlineData(0d, 0d, -1d, "accuracyMeters")]
    public void Constructor_ImpossiblePosition_NamesTheField(double? latitude, double? longitude, double? accuracy, string field)
    {
        var exception = Assert.ThrowsAny<ArgumentException>(() => Create(latitude: latitude, longitude: longitude, accuracy: accuracy));

        Assert.Equal(field, exception.ParamName);
    }

    [Fact]
    public void Constructor_NotesOverTheLimit_AreRefused()
    {
        Assert.Equal(Intake.NotesMaxLength, Create(notes: new string('n', Intake.NotesMaxLength)).Notes!.Length);

        Assert.Equal("notes", Assert.Throws<ArgumentException>(() => Create(notes: new string('n', Intake.NotesMaxLength + 1))).ParamName);
    }

    [Fact]
    public void Constructor_UnknownConditionOrEmptyId_IsRefused()
    {
        Assert.Equal("condition", Assert.Throws<ArgumentOutOfRangeException>(() => Create(condition: (ParcelCondition)9)).ParamName);
        Assert.Equal("id", Assert.Throws<ArgumentException>(() => Create(id: Guid.Empty)).ParamName);
    }

    private static Intake Create(
        Guid? id = null, ParcelCondition condition = ParcelCondition.Good, string? notes = null,
        double? latitude = null, double? longitude = null, double? accuracy = null, DateTimeOffset? captured = null) =>
        new(id ?? new Guid("0199c1d2-7a4e-7b11-9c3d-2f6a8b1e4d10"), new TrackingNumber("APX-24000001"), condition, notes, latitude, longitude, accuracy, captured ?? Captured, Captured.AddHours(3));
}
