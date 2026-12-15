using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using ApexPost.Admin.Components;
using ApexPost.Client;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace ApexPost.Admin.Tests.Architecture;

/// <summary>
/// The panel talks to the API only (brief, Part B): it has no data-access library and none of the server's projects,
/// it makes no HTTP calls of its own beside the typed client, and every page that calls the API ends the session on a
/// 401. A new page cannot forget its Admin role either.
/// </summary>
public sealed partial class AdminArchitectureTests
{
    private static readonly Assembly Panel = typeof(AdminPage).Assembly;

    // Data access, and the server's own layers. OpenTelemetry's SqlClient instrumentation is not here: it only listens
    // to diagnostic events, opens no connection, and comes with the shared telemetry setup.
    private static readonly string[] Forbidden =
    [
        "Microsoft.EntityFrameworkCore", "Microsoft.Data.SqlClient", "System.Data.SqlClient", "Dapper",
        "ApexPost.Infrastructure", "ApexPost.Application", "ApexPost.Domain", "ApexPost.Api",
    ];

    [Fact]
    public void The_panel_ships_no_data_access_library_and_none_of_the_servers_projects()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ApexPost.Admin.deps.json")));
        var libraries = manifest.RootElement.GetProperty("libraries").EnumerateObject().Select(library => library.Name.Split('/')[0]).ToList();

        Assert.Contains("ApexPost.Client", libraries);
        Assert.DoesNotContain(libraries, library => Forbidden.Any(name => library.StartsWith(name, StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(["ApexPost.Admin", "ApexPost.Client", "ApexPost.Observability"], libraries.Where(library => library.StartsWith("ApexPost.", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_panel_assembly_references_none_of_them_either() =>
        Assert.DoesNotContain(Panel.GetReferencedAssemblies(), reference => Forbidden.Any(forbidden => reference.Name!.StartsWith(forbidden, StringComparison.OrdinalIgnoreCase)));

    [Fact]
    public void No_source_file_opens_a_database_or_makes_its_own_http_calls()
    {
        var root = Path.Combine(RepositoryRoot(), "src", "ApexPost.Admin");
        var files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".razor", StringComparison.Ordinal))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(files);

        var offences = files.SelectMany(file => DirectAccess().Matches(File.ReadAllText(file)).Select(match => $"{Path.GetRelativePath(root, file)}: {match.Value}")).ToList();

        Assert.Empty(offences);
    }

    [Fact]
    public void Every_page_needs_the_admin_role_unless_it_is_one_of_the_open_ones()
    {
        string[] open = ["Login", "AccessDenied", "Error", "NotFound"];
        var pages = Panel.GetTypes().Where(type => type.GetCustomAttribute<RouteAttribute>() is not null).ToList();
        Assert.Contains(pages, page => page.Name == "ShipmentDetails");

        foreach (var page in pages)
        {
            if (open.Contains(page.Name))
            {
                Assert.NotNull(page.GetCustomAttribute<AllowAnonymousAttribute>());
                continue;
            }

            Assert.True(page.GetCustomAttributes<AuthorizeAttribute>().Any(authorize => authorize.Roles == "Admin"), $"{page.Name} must have [Authorize(Roles = \"Admin\")].");
        }
    }

    [Fact]
    public void Every_component_that_calls_the_api_ends_the_session_on_a_401()
    {
        var callers = Panel.GetTypes()
            .Where(type => type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Any(property => property.PropertyType == typeof(IApexPostClient) && property.GetCustomAttribute<InjectAttribute>() is not null))
            .ToList();
        Assert.Contains(callers, caller => caller.Name == "ShipmentList");

        Assert.All(callers, caller => Assert.True(caller.IsSubclassOf(typeof(AdminPage)), $"{caller.Name} calls the API but does not inherit AdminPage."));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ApexPost.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("ApexPost.slnx was not found above the test's folder.");
    }

    [GeneratedRegex(@"new\s+HttpClient\s*\(|@inject\s+HttpClient\b|\bIHttpClientFactory\b|\bDbContext\b|\bSqlConnection\b|\bSqlCommand\b|\bFromSql", RegexOptions.CultureInvariant)]
    private static partial Regex DirectAccess();
}
