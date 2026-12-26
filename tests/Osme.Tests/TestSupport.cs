// SPDX-License-Identifier: LGPL-3.0-or-later
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Osme.Tests;

public static class Repo
{
    public static readonly string Root = FindRoot();
    public static readonly string Packages = Path.Combine(Root, "artifacts", "packages");
    public static readonly string LoaderPackages = Path.Combine(Root, "artifacts", "test-packages", "loader");
    public static readonly string BoundaryPackages = Path.Combine(Root, "artifacts", "test-packages", "boundary");

    /// <summary>One package (gamma) with two documents and two factory roles.</summary>
    public static readonly string RolePackages = Path.Combine(Root, "artifacts", "test-packages", "roles");

    /// <summary>Packages whose factory roles are badly declared: none of them may load.</summary>
    public static readonly string BadRolePackages = Path.Combine(Root, "artifacts", "test-packages", "bad-roles");

    /// <summary>One package (flow) whose document has states, a field a state requires and a field that points at an account.</summary>
    public static readonly string FlowPackages = Path.Combine(Root, "artifacts", "test-packages", "flow");

    /// <summary>One package (talk) with four documents: one takes comments and attachments, one only comments, one only attachments, one neither.</summary>
    public static readonly string TalkPackages = Path.Combine(Root, "artifacts", "test-packages", "talk");

    /// <summary>One package (shelf) with a catalog (kind) and a document (item) that points at it twice.</summary>
    public static readonly string ShelfPackages = Path.Combine(Root, "artifacts", "test-packages", "shelf");

    /// <summary>The shelf package as it was before: its item has the kind as a fixed list.</summary>
    public static readonly string ShelfOldPackages = Path.Combine(Root, "artifacts", "test-packages", "shelf-old");

    /// <summary>A package with a document badly declared that is neither a catalog nor a reference: the server must not start.</summary>
    public static readonly string BadDocumentPackages = Path.Combine(Root, "artifacts", "test-packages", "bad-documents");

    /// <summary>Packages whose catalogs or references are badly declared: none of them may load.</summary>
    public static readonly string BadCatalogPackages = Path.Combine(Root, "artifacts", "test-packages", "bad-catalogs");

    /// <summary>Packages with their own texts: polyglot, with a document in both languages and another with gaps, and anglo, only in English.</summary>
    public static readonly string PolyglotPackages = Path.Combine(Root, "artifacts", "test-packages", "polyglot");

    /// <summary>A package (garbled) whose texts cannot be read: it must not load.</summary>
    public static readonly string BadTranslationPackages = Path.Combine(Root, "artifacts", "test-packages", "bad-translations");

    private static Lazy<string> Together(params string[] sources) => new(() =>
    {
        var folder = Directory.CreateTempSubdirectory("osme-mixed-packages-").FullName;
        foreach (var source in sources)
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(folder, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
        return folder;
    });

    private static readonly Lazy<string> Mixed = Together(Packages, RolePackages);

    /// <summary>The real packages (itdesk) together with gamma, for what needs two packages.</summary>
    public static string MixedPackages => Mixed.Value;

    private static readonly Lazy<string> HalfReadable = Together(BadTranslationPackages, PolyglotPackages);

    /// <summary>A package whose texts cannot be read (garbled) next to two that are well (anglo and polyglot).</summary>
    public static string HalfReadablePackages => HalfReadable.Value;

    /// <summary>OSME_DB from the environment, or from the .env file at the repository root.</summary>
    public static string ConnectionString()
    {
        const string name = "OSME_DB";
        var value = Environment.GetEnvironmentVariable(name);
        var envFile = Path.Combine(Root, ".env");
        if (string.IsNullOrWhiteSpace(value) && File.Exists(envFile))
            value = File.ReadLines(envFile)
                .Where(line => line.StartsWith(name + "="))
                .Select(line => line[(name.Length + 1)..].Trim('"'))
                .FirstOrDefault();
        return !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException("Tests need PostgreSQL: set OSME_DB or copy .env.example to .env.");
    }

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "global.json")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}

/// <summary>A real, empty PostgreSQL database that lives for one test.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _name = "osme_test_" + Guid.NewGuid().ToString("N");

    public string ConnectionString { get; private set; } = "";
    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public static async Task<TestDatabase> CreateAsync()
    {
        var database = new TestDatabase();
        await AdminAsync($"CREATE DATABASE {database._name}");
        database.ConnectionString = new NpgsqlConnectionStringBuilder(Repo.ConnectionString()) { Database = database._name }.ToString();
        database.DataSource = NpgsqlDataSource.Create(database.ConnectionString);
        return database;
    }

    public async Task<T?> ScalarAsync<T>(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        return (T?)await command.ExecuteScalarAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await AdminAsync($"DROP DATABASE IF EXISTS {_name} WITH (FORCE)");
    }

    private static async Task AdminAsync(string sql)
    {
        await using var admin = NpgsqlDataSource.Create(Repo.ConnectionString());
        await using var command = admin.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}

/// <summary>The real server, in memory, against a given database and packages folder.</summary>
public sealed class OsmeApp(string connectionString, string packagesPath, string? dataPath = null) : WebApplicationFactory<Program>
{
    public const string Origin = "https://localhost";
    public const string AdministratorUsername = "admin";
    public const string AdministratorName = "Ana Admin";
    public const string Password = AccessDatabase.Password;

    /// <summary>The password the system account gives itself in the tests, in place of the temporary one.</summary>
    public const string SystemPassword = "Sys-tem-0wn!";

    /// <summary>An address of the local network, for the requests that must not come from the server's machine.</summary>
    public const string OtherMachine = "192.168.1.50";

    /// <summary>Where the initial setup of the tests is done from, and where their administrator signs in from.</summary>
    public const string SetupMachine = "192.168.1.99";

    // The server in memory has no connection, so no caller address: this header gives the request one.
    private const string RemoteAddressHeader = "X-Test-Remote-Address";

    // Where this server keeps its certificate; gone with the server.
    // A folder given from outside is of whoever gave it: this server does not take it away.
    private readonly string _dataPath = dataPath ?? Path.Combine(Path.GetTempPath(), "osme-data-" + Guid.NewGuid().ToString("N"));

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && dataPath is null && Directory.Exists(_dataPath)) Directory.Delete(_dataPath, recursive: true);
    }

    /// <summary>Where this server keeps what it writes to disk: its certificate and the attached files.</summary>
    public string DataPath => _dataPath;

    private Osme.Core.Documents.Attachments? _attachments;

    /// <summary>The attachments of this server, for the tests that clean what waited too long.</summary>
    public Osme.Core.Documents.Attachments Attachments
    {
        get
        {
            _ = Server; // starts the server
            return _attachments!;
        }
    }

    /// <summary>Everything the server wrote to its log.</summary>
    public CapturingLogger Log { get; } = new();

    /// <summary>The clock of the server, moved by hand.</summary>
    public TestClock Clock { get; } = new() { Now = DateTimeOffset.UtcNow };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("OSME_DB", connectionString);
        builder.UseSetting("Osme:PackagesPath", packagesPath);
        builder.UseSetting("Osme:DataPath", _dataPath);
        builder.ConfigureLogging(logging => logging.AddProvider(Log));
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<Osme.Core.Access.SystemPasswordIssued>(password => _temporaryPassword = password);
            services.AddSingleton<Osme.Core.Documents.AttachmentsStarted>(attachments => _attachments = attachments);
            services.AddSingleton<IStartupFilter>(new RemoteAddressFilter());
        });
    }

    /// <summary>
    /// A browser of its own (own cookies) on the server's machine, or on <paramref name="from"/>.
    /// It sends the Origin of the server, as a page of the server would.
    /// </summary>
    public HttpClient Browser(string? from = null, string? origin = Origin)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(Origin) });
        if (origin is not null) client.DefaultRequestHeaders.Add("Origin", origin);
        if (from is not null) client.DefaultRequestHeaders.Add(RemoteAddressHeader, from);
        return client;
    }

    private string? _temporaryPassword;
    private bool _systemHasOwnPassword;

    /// <summary>
    /// The temporary password of the system account, as the start of this server issued it.
    /// Null when the account already existed: only the start that creates or resets it has one.
    /// </summary>
    public string? TemporaryPassword()
    {
        _ = Server; // starts the server
        return _temporaryPassword;
    }

    public static object SetupForm(string username = AdministratorUsername, string password = Password) => new
    {
        company_name = "Acme", given_name = "Ana", first_surname = "Admin", username, password,
    };

    /// <summary>
    /// A browser signed in as the system account with a password of its own: the first time, it
    /// gets in with the temporary one and changes it, as whoever installs does.
    /// </summary>
    public async Task<HttpClient> SystemAsync(string? from = null)
    {
        var client = Browser(from);
        var isFirst = TemporaryPassword() is not null && !_systemHasOwnPassword;
        var entered = await SignInAsync(client, "system", isFirst ? _temporaryPassword! : SystemPassword);
        if (entered.Status != System.Net.HttpStatusCode.OK)
            throw new InvalidOperationException($"The system account could not get in: {entered.Body}");
        if (!isFirst) return client;

        var changed = await ApiTests.Send(client, HttpMethod.Post, "/api/session/password", new
        {
            current_password = _temporaryPassword, password = SystemPassword,
        });
        if (changed.Status != System.Net.HttpStatusCode.OK)
            throw new InvalidOperationException($"The system account could not change its password: {changed.Body}");
        _systemHasOwnPassword = true;
        return client;
    }

    /// <summary>
    /// A browser signed in as the administrator, a person. While the installation has no company,
    /// the initial setup is done first, through the system account.
    /// </summary>
    public async Task<HttpClient> AdministratorAsync()
    {
        // All of it from another machine, so the sign-ins of this address stay the ones of the test;
        // and the system account leaves, so the only session left is the one of the administrator.
        var state = await ApiTests.Send(Browser(SetupMachine), HttpMethod.Get, "/api/session");
        if (!state.Body.GetProperty("data").TryGetProperty("company", out _))
        {
            var system = await SystemAsync(SetupMachine);
            var setup = await ApiTests.Send(system, HttpMethod.Post, "/api/setup", SetupForm());
            if (setup.Status != System.Net.HttpStatusCode.Created)
                throw new InvalidOperationException($"The initial setup of the tests was refused: {setup.Body}");
            await ApiTests.Send(system, HttpMethod.Delete, "/api/session");
        }

        var client = Browser(SetupMachine);
        var entered = await SignInAsync(client, AdministratorUsername);
        client.DefaultRequestHeaders.Remove(RemoteAddressHeader);
        return entered.Status == System.Net.HttpStatusCode.OK
            ? client
            : throw new InvalidOperationException($"The test administrator could not get in: {entered.Body}");
    }

    public static Task<(System.Net.HttpStatusCode Status, System.Text.Json.JsonElement Body)> SignInAsync(
        HttpClient client, string username, string password = Password) =>
        ApiTests.Send(client, HttpMethod.Post, "/api/session", new { username, password });

    private sealed class RemoteAddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, following) =>
            {
                context.Connection.RemoteIpAddress = context.Request.Headers.TryGetValue(RemoteAddressHeader, out var address)
                    ? System.Net.IPAddress.Parse(address.ToString())
                    : System.Net.IPAddress.Loopback;
                context.Request.Headers.Remove(RemoteAddressHeader);
                await following(context);
            });
            next(app);
        };
    }
}

public sealed class CapturingLogger : ILogger, ILoggerProvider
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<(LogLevel Level, string Message)> _entries = new();

    public IReadOnlyCollection<(LogLevel Level, string Message)> Entries => _entries;

    public ILogger CreateLogger(string categoryName) => this;
    public void Dispose() { }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        _entries.Enqueue((logLevel, formatter(state, exception)));
}
