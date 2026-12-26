// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
using Osme.Core.Access;
using Osme.Host;

namespace Osme.Tests;

/// <summary>
/// The server as the Windows installer runs it: with its settings in a file, and asked for a
/// password of the system account without serving anything (change 0-5-1). Each one runs the
/// real program, in its own process.
/// </summary>
public class InstalledServerTests
{
    private sealed record Run(int ExitCode, string Output, string Error);

    private static async Task<Run> RunAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardError = true, RedirectStandardOutput = true };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        // What the settings file says wins over a variable of the machine: this one leads nowhere.
        start.Environment["OSME_DB"] = "Host=127.0.0.1;Port=1;Database=wrong;Username=wrong;Timeout=2";

        using var process = Process.Start(start)!;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var error = process.StandardError.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            return new Run(process.ExitCode, await output, await error);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }

    private static string SettingsWith(string connectionString)
    {
        var path = Path.Combine(Path.GetTempPath(), $"osme-settings-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new { OSME_DB = connectionString }));
        return path;
    }

    // --- 3.1 the version ---

    [Fact]
    public void The_server_carries_the_version_written_in_the_repository()
    {
        var written = XDocument.Load(Path.Combine(Repo.Root, "Directory.Build.props")).Descendants("Version").Single().Value;

        Assert.Equal(written, typeof(Program).Assembly.GetName().Version!.ToString(3));
        Assert.Equal(written, typeof(SystemAccount).Assembly.GetName().Version!.ToString(3));
    }

    // --- 3.2 the settings file ---

    [Fact]
    public void The_settings_file_is_taken_out_of_the_arguments_and_the_rest_stay_in_order()
    {
        var without = SettingsFile.TakeFrom(["--Osme:Port=6000"]);
        var with = SettingsFile.TakeFrom(["--Osme:Port", "6000", "--settings-file", "/x/osme.json", "--reset-system-password"]);

        Assert.Null(without.Path);
        Assert.Equal(["--Osme:Port=6000"], without.Others);
        Assert.Equal("/x/osme.json", with.Path);
        Assert.Equal(["--Osme:Port", "6000", "--reset-system-password"], with.Others);
    }

    [Theory]
    [InlineData("--settings-file")]
    [InlineData("--settings-file", "--reset-system-password")]
    [InlineData("--settings-file", " ")]
    [InlineData("--settings-file=/x/osme.json")]
    [InlineData("--Settings-File", "/x/osme.json")]
    [InlineData("--settings-file", "/x/osme.json", "--settings-file", "/y/osme.json")]
    public void A_settings_file_badly_asked_for_stops_the_start_saying_how_it_is_written(params string[] arguments)
    {
        Assert.Contains("--settings-file <path>", Assert.Throws<ArgumentException>(() => SettingsFile.TakeFrom(arguments)).Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ \"OSME_DB\": ")]
    public async Task A_settings_file_that_is_missing_or_cannot_be_read_stops_the_start_naming_it(string? content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"osme-settings-{Guid.NewGuid():N}.json");
        if (content is not null) await File.WriteAllTextAsync(path, content);

        var run = await RunAsync("--settings-file", path);
        File.Delete(path);

        Assert.NotEqual(0, run.ExitCode);
        Assert.Contains(path, run.Error);
    }

    // --- 3.4 a new password for the system account, and nothing else ---

    [Fact]
    public async Task On_an_empty_database_it_creates_the_account_says_only_its_password_and_ends()
    {
        await using var database = await TestDatabase.CreateAsync();
        var settings = SettingsWith(database.ConnectionString);

        var run = await RunAsync("--settings-file", settings, "--issue-system-password");
        File.Delete(settings);

        Assert.True(run.ExitCode == 0, run.Error);
        var password = Assert.Single(run.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Assert.DoesNotContain(password, run.Error);
        Assert.Contains("system account system created", run.Error);

        // The server that starts next finds the account and leaves its password as it is.
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        Assert.Null(app.TemporaryPassword());
        Assert.Equal(System.Net.HttpStatusCode.OK, (await OsmeApp.SignInAsync(app.Browser(), "system", password)).Status);
    }

    [Fact]
    public async Task With_a_server_running_it_changes_the_password_ends_only_the_sessions_of_system_and_the_server_goes_on()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var administrator = await app.AdministratorAsync();
        var system = await app.SystemAsync();
        var settings = SettingsWith(database.ConnectionString);

        var run = await RunAsync("--issue-system-password", "--settings-file", settings);
        File.Delete(settings);

        Assert.True(run.ExitCode == 0, run.Error);
        var password = run.Output.Trim();
        Assert.DoesNotContain(password, run.Error);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await ApiTests.Send(administrator, HttpMethod.Get, "/api/packages")).Status);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await ApiTests.Send(system, HttpMethod.Get, "/api/packages")).Status);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await OsmeApp.SignInAsync(app.Browser(), "system", OsmeApp.SystemPassword)).Status);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await OsmeApp.SignInAsync(app.Browser(), "system", password)).Status);
    }

    [Fact]
    public async Task Without_a_database_it_says_why_ends_badly_and_shows_no_password()
    {
        var settings = SettingsWith("Host=127.0.0.1;Port=1;Database=osme;Username=osme;Password=not-shown;Timeout=2");

        var run = await RunAsync("--settings-file", settings, "--issue-system-password");
        File.Delete(settings);

        Assert.NotEqual(0, run.ExitCode);
        Assert.Empty(run.Output.Trim());
        Assert.DoesNotContain("not-shown", run.Error);
    }
}
