using System.Text.RegularExpressions;

namespace ApexPost.UnitTests.Observability;

/// <summary>
/// OBSERVABILITY.md, "Message templates only". The build enforces it for Microsoft's ILogger: CA2254 is an error in
/// .editorconfig. CA2254 does not know Serilog's own logger, so this test also scans the app's source for a log call,
/// of either library, whose message is an interpolated string.
/// </summary>
public sealed partial class LogMessageTemplateTests
{
    [Theory]
    [InlineData("logger.LogInformation($\"Courier {id} signed in\");")]
    [InlineData("_logger.LogWarning( $\"Retry {n}\", n);")]
    [InlineData("logger.Log(LogLevel.Error, $\"Failed {x}\");")]
    [InlineData("Log.Information($@\"Started {name}\");")]
    [InlineData("logger.Error(@$\"Failed {x}\");")]
    public void The_scan_finds_an_interpolated_message(string line) => Assert.Matches(InterpolatedLogCall(), line);

    [Theory]
    [InlineData("logger.LogInformation(\"Courier {CourierId} signed in\", id);")]
    [InlineData("logger.LogError(exception, \"Failed {Path}\", path);")]
    [InlineData("Log.Information(\"Started {Application}\", name);")]
    [InlineData("var message = $\"Shown to the user {name}\";")]
    public void The_scan_leaves_a_template_or_other_interpolation_alone(string line) => Assert.DoesNotMatch(InterpolatedLogCall(), line);

    [Fact]
    public void No_log_call_in_the_app_source_has_an_interpolated_message()
    {
        var offenders = Directory.EnumerateFiles(RepositoryFiles.PathOf("src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, number: index + 1)))
            .Where(item => InterpolatedLogCall().IsMatch(item.line))
            .Select(item => $"{Path.GetRelativePath(RepositoryFiles.Root, item.file)}:{item.number}")
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void The_build_treats_a_varying_log_template_as_an_error()
    {
        var editorConfig = File.ReadAllLines(RepositoryFiles.PathOf(".editorconfig")).Select(line => line.Trim());

        Assert.Contains("dotnet_diagnostic.CA2254.severity = error", editorConfig);
    }

    // A Microsoft (LogX / Log(level, ...)) or Serilog (Verbose ... Fatal) call whose first string argument is interpolated.
    [GeneratedRegex(@"\.(Log(Trace|Debug|Information|Warning|Error|Critical)?|Verbose|Debug|Information|Warning|Error|Fatal)\((\s*[\w.]+\s*,)*\s*(\$@?|@\$)""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex InterpolatedLogCall();
}
