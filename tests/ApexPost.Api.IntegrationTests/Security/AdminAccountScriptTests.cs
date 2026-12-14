using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using ApexPost.Api.IntegrationTests.Hosting;
using ApexPost.Infrastructure.Security;
using Microsoft.AspNetCore.Hosting;

namespace ApexPost.Api.IntegrationTests.Security;

/// <summary>
/// Week 6, B1: scripts/admin/Set-AdminAccount.ps1 is how an admin account is made. The hash it writes is checked here
/// against the API itself, so the script and Pbkdf2PasswordHasher cannot drift apart. The script runs in -HashOnly
/// mode, so no user-secret is touched. Windows PowerShell on Windows, PowerShell 7 (pwsh) elsewhere, as in CI.
/// </summary>
public sealed class AdminAccountScriptTests
{
    [Fact]
    public async Task The_hash_the_script_makes_signs_in_to_the_api()
    {
        var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));

        var (exitCode, output, _) = await RunScriptAsync(password);

        Assert.Equal(0, exitCode);
        var hash = output.Trim();
        Assert.Equal(Pbkdf2PasswordHasher.DefaultIterations, Pbkdf2PasswordHasher.IterationsOf(hash));
        Assert.DoesNotContain(password, hash, StringComparison.Ordinal);
        Assert.True(new Pbkdf2PasswordHasher().Verify(password, hash), "The script and Pbkdf2PasswordHasher make the same hash.");
        await using var api = new OfflineApiFactory().WithWebHostBuilder(builder => builder
            .UseSetting("AdminAccounts:Accounts:0:UserName", "script.admin")
            .UseSetting("AdminAccounts:Accounts:0:PasswordHash", hash));
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        using var response = await client.PostAsJsonAsync("/api/v2/auth/token", new { userName = "script.admin", password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_password_shorter_than_12_characters_is_refused_and_nothing_is_written()
    {
        var (exitCode, output, error) = await RunScriptAsync("too-short");

        Assert.NotEqual(0, exitCode);
        Assert.Equal(string.Empty, output.Trim());
        Assert.Contains("shorter than 12 characters. Nothing was changed.", error, StringComparison.Ordinal);
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunScriptAsync(string password)
    {
        var script = RepositoryFiles.PathOf("scripts", "admin", "Set-AdminAccount.ps1");
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "powershell" : "pwsh")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        // Process scope only: the machine's execution policy is not changed.
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command",
            $"& '{script}' -UserName script.admin -HashOnly -Password (ConvertTo-SecureString '{password}' -AsPlainText -Force)" })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(2));
        return (process.ExitCode, await output, await error);
    }
}
