// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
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

    private static ProcessStartInfo TheProgram(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardError = true, RedirectStandardOutput = true };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        // What the settings file says wins over the variables of the machine: these lead nowhere.
        start.Environment["OSME_DB"] = "Host=127.0.0.1;Port=1;Database=wrong;Username=wrong;Timeout=2";
        start.Environment["Osme__Port"] = "1";
        return start;
    }

    private static async Task<Run> RunAsync(params string[] arguments)
    {
        using var process = Process.Start(TheProgram(arguments))!;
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

    [Fact]
    public async Task The_settings_file_gives_the_connection_the_port_and_the_folders()
    {
        await using var database = await TestDatabase.CreateAsync();
        var folder = Directory.CreateTempSubdirectory("osme-installed-").FullName;
        var data = Path.Combine(folder, "data");
        var settings = Path.Combine(folder, "osme.json");
        var port = FreePort();
        await File.WriteAllTextAsync(settings, JsonSerializer.Serialize(new
        {
            OSME_DB = database.ConnectionString,
            Osme = new { Port = port, DataPath = data, PackagesPath = Repo.Packages },
        }));

        using var process = Process.Start(TheProgram("--settings-file", settings))!;
        try
        {
            // Read as it comes: a full pipe would stop the server.
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            Assert.True(await AnswersAsync(port, process), "the server did not answer on the port of the file");
            Assert.True(File.Exists(Path.Combine(data, InstallationCertificate.FileName)));
            // What the installer asks for, with the server at work.
            var toTrust = await RunAsync("--settings-file", settings, InstallationCertificate.ToTrustArgument);
            Assert.Equal((0, InstallationCertificate.ToTrust(data)), (toTrust.ExitCode, toTrust.Output.Trim()));
            await using var tickets = database.DataSource.CreateCommand("select to_regclass('itdesk.ticket') is not null");
            Assert.True((bool)(await tickets.ExecuteScalarAsync())!);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            Directory.Delete(folder, recursive: true);
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Whether it answers within a minute; it stops waiting as soon as the program ends.</summary>
    private static async Task<bool> AnswersAsync(int port, Process process)
    {
        // Self-signed: accepted here, as the person does once in the browser.
        using var browser = new HttpClient(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
        });
        for (var waited = Stopwatch.StartNew(); waited.Elapsed < TimeSpan.FromSeconds(60) && !process.HasExited; await Task.Delay(200))
        {
            try
            {
                using var answer = await browser.GetAsync($"https://127.0.0.1:{port}/api/session");
                return true;
            }
            catch (HttpRequestException)
            {
                // Not listening yet.
            }
        }
        return false;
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
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(app.Browser(), "system", password)).Status);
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
        Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(administrator, HttpMethod.Get, "/api/packages")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiTests.Send(system, HttpMethod.Get, "/api/packages")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await OsmeApp.SignInAsync(app.Browser(), "system", OsmeApp.SystemPassword)).Status);
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(app.Browser(), "system", password)).Status);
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
