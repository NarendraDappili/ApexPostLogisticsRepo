using System.Text.RegularExpressions;

namespace ApexPost.Api.IntegrationTests.Security;

/// <summary>
/// Finds the tests' recipient phone, +44 20 7946 0000, in what a log or trace would write: its last eight digits in any
/// spelling, or 7946 on its own, as a partly masked number would leave it. Four digits also turn up by chance inside
/// a correlation ID, a GUID or a duration, so digits that are part of a longer value do not count.
/// </summary>
internal static partial class RecipientPhoneTrace
{
    public static bool IsIn(string written) => Trace().IsMatch(written);

    [GeneratedRegex("7946[ -]?0000|(?<![0-9A-Za-z.-])7946(?![0-9A-Za-z-])", RegexOptions.CultureInvariant)]
    private static partial Regex Trace();
}

public sealed class RecipientPhoneTraceTests
{
    [Theory]
    [InlineData("Phone=+44 20 7946 0000")]
    [InlineData("Phone=+442079460000")]
    [InlineData("Phone=020-7946-0000")]
    [InlineData("Phone=*** 7946 ****")]
    [InlineData("Phone=***7946***")]
    [InlineData("Phone=\"7946\"")]
    public void The_phone_is_found_whole_or_partly_masked(string written) => Assert.True(RecipientPhoneTrace.IsIn(written));

    [Theory]
    [InlineData("CorrelationId=\"39b739cfc7946f0fbd653a1e2907b8\"")]
    [InlineData("ActionId=\"2c85f198-7946-43fc-a1b3-cad58c0814fb\"")]
    [InlineData("responded 200 in 12.7946 ms")]
    public void The_same_digits_inside_an_id_or_a_duration_are_not_the_phone(string written) => Assert.False(RecipientPhoneTrace.IsIn(written));
}
