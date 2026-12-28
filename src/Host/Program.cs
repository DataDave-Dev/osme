// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Logging.EventLog;
using Npgsql;
using Osme.Core.Access;
using Osme.Core.Documents;
using Osme.Core.Packages;
using Osme.Host;

// Taken out before the configuration reads the arguments: it would take the one after it as its value.
var (settingsFile, arguments) = SettingsFile.TakeFrom(args);
var resetSystemPassword = SystemAccount.IsResetAsked(arguments);
var onlyIssuesPassword = SystemAccount.IsIssueAsked(arguments);
var isWindowsService = WindowsServiceHelpers.IsWindowsService();
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = [.. arguments.Where(argument => argument is not (SystemAccount.ResetArgument or SystemAccount.IssueArgument or InstallationCertificate.ToTrustArgument))],
    // Windows starts its services in a folder of its own, not in the one of the program.
    ContentRootPath = isWindowsService ? AppContext.BaseDirectory : null,
});
// The last one added wins: what the installation says is not changed by a variable of the machine.
if (settingsFile is not null) builder.Configuration.AddJsonFile(Path.GetFullPath(settingsFile), optional: false);
string DataPath() => Path.GetFullPath(builder.Configuration["Osme:DataPath"] ?? "data", builder.Environment.ContentRootPath);
// Asked by the installer of Windows, which may do it with the server at work.
if (arguments.Contains(InstallationCertificate.ToTrustArgument))
{
    Console.Out.WriteLine(InstallationCertificate.ToTrust(DataPath()));
    return;
}
builder.Services.AddWindowsService(service => service.ServiceName = "OSME");
if (OperatingSystem.IsWindows() && isWindowsService) builder.Services.AddSingleton<IHostLifetime, PromptServiceLifetime>();
// Run by hand, the server says the password of the system account on its console: the log of
// Windows, which .NET also writes to, is read by people who do not run the server. The run that
// only issues a password writes none to any log, so there it stays on record that one was asked for.
if (OperatingSystem.IsWindows() && !isWindowsService && !onlyIssuesPassword)
    builder.Logging.AddFilter<EventLogLoggerProvider>(null, LogLevel.None);
// What this run says on its output is the password and nothing else.
if (onlyIssuesPassword)
    builder.Services.Configure<ConsoleLoggerOptions>(console => console.LogToStandardErrorThreshold = LogLevel.Trace);

// Every interface, one port, and only over an encrypted connection: whoever types http:// does not connect.
// The certificate is the installation's own; Kestrel asks for it on every connection, so a renewal needs no restart.
var port = builder.Configuration.GetValue("Osme:Port", 5080);
InstallationCertificate? certificate = null;
builder.WebHost.ConfigureKestrel(kestrel => kestrel.ListenAnyIP(port, listen =>
    listen.UseHttps(https => https.ServerCertificateSelector = (_, _) => certificate!.Current)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.ConfigureHttpJsonOptions(json =>
    json.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)));

var connectionString = builder.Configuration["OSME_DB"];
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Set the OSME_DB environment variable to the PostgreSQL connection string. See .env.example.");

var app = builder.Build();
// Before all the work of the start, which may take longer than Windows waits.
if (isWindowsService) await app.Services.GetRequiredService<IHostLifetime>().WaitForStartAsync(CancellationToken.None);

// The core's own tables come first: packages point at them.
await using var dataSource = NpgsqlDataSource.Create(connectionString);
await CoreSchema.EnsureAsync(dataSource);

// Access events go to the log of the server, without passwords nor tokens: the one exception is
// the temporary password of the system account, in the single line that hands it over.
var accessLog = new AccessLog(app.Logger);

if (onlyIssuesPassword)
{
    var password = await SystemAccount.EnsureAsync(
        dataSource, app.Services.GetRequiredService<TimeProvider>(), accessLog, resetPassword: true, writesPassword: false);
    // Disposed first: what the console still had to write is written before this ends.
    await app.DisposeAsync();
    Console.Out.WriteLine(password);
    return;
}

// Every installation has the system account. Only an argument of this start gives it a new
// password: a setting or a variable left in place would change it at every start.
if (await SystemAccount.EnsureAsync(
        dataSource, app.Services.GetRequiredService<TimeProvider>(), accessLog,
        resetPassword: resetSystemPassword, writesPassword: !isWindowsService) is { } issued)
    app.Services.GetService<SystemPasswordIssued>()?.Invoke(issued);

var packagesPath = Path.GetFullPath(
    builder.Configuration["Osme:PackagesPath"] ?? "packages",
    builder.Environment.ContentRootPath);
var clock = app.Services.GetRequiredService<TimeProvider>();
// One clock for the records, their comments and their files: the change log orders them by it.
var ordered = new OrderedClock(clock);
var store = new DocumentStore(dataSource, ordered);

// A document that already has records is not made a catalog: its package is left out, with the ones that depend on it.
// ponytail: asked of the database while the packages load, one at a time and waited for; it happens once, at the start.
var packages = PackageLoader.Load(packagesPath, app.Logger, declared =>
    store.WithRecordsBeforeBeingCatalogsAsync(declared).GetAwaiter().GetResult() is [var first, ..]
        ? $"'{first.Name}' already has records and cannot be made a catalog"
        : null);
var documents = packages.SelectMany(p => p.Documents).ToDictionary(d => d.Key);
// Before its values are created: their names are compared in every language.
store.SetTranslations(packages);
// All of it in one go: the catalogs first, with their factory values, then what points at them.
await store.EnsureStructureAsync([.. documents.Values], app.Logger);

var dataPath = DataPath();
// Before anything is written or cleared in it: the folder is of one server at a time.
var held = DataFolder.Hold(dataPath);
app.Lifetime.ApplicationStopped.Register(held.Dispose);
certificate = new InstallationCertificate(dataPath, clock, app.Logger);
certificate.Ensure();
_ = certificate.CheckDailyAsync(app.Lifetime.ApplicationStopping);
var sessions = new Sessions(dataSource, clock);
var setup = new InitialSetup(dataSource, clock);

// What can be granted comes from the loaded packages; their factory roles are created once.
var catalog = new PermissionCatalog(packages);
var roles = new Roles(dataSource, catalog, clock);
roles.SetTranslations(packages);
await roles.SeedAsync(packages.SelectMany(p => p.FactoryRoles), app.Logger);

var accounts = new Accounts(dataSource, sessions, catalog, clock, accessLog);
var access = new AccessApi(setup, sessions, new SignIn(dataSource, sessions, clock, accessLog), accounts, accessLog, roles);

var translations = new Translations(packages);

// First of all: the headers also go on what the handler below answers after a failure.
SecurityHeaders.Use(app);
app.UseExceptionHandler(errors => errors.Run(async context =>
{
    var failure = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    app.Logger.LogError(failure, "Unhandled error on {Path}", context.Request.Path);
    await Api.Fail(StatusCodes.Status500InternalServerError, "internal").ExecuteAsync(context);
}));

app.UseDefaultFiles();
app.UseStaticFiles();

RequestBodies.UseDeclaredLimit(app);
access.UseGate(app);
RequestBodies.UseLimitAndTexts(app);
access.UseLine(app);
access.MapRoutes(app);
new RolesApi(roles, catalog, accessLog, documents, translations).MapRoutes(app);
new UsersApi(
    new AccountAdministration(dataSource, sessions, clock, accessLog), new CoreSettings(dataSource, clock), accessLog, roles).MapRoutes(app);

// Needs a session and nothing else: it says what is installed, not what it holds.
app.MapGet("/api/packages", (HttpContext context) =>
{
    var lang = RequestLanguage.Resolve(context.Request);
    return Api.Ok(packages
        .OrderBy(p => p.Manifest.Name, StringComparer.Ordinal)
        .Select(p => new
        {
            p.Manifest.Name,
            p.Manifest.Version,
            Label = translations.PackageLabel(p.Manifest.Name, p.Manifest.Label, lang),
            p.HasLogo,
        }));
});

// The logo of a package, for the header of the interface and for the screens before a session:
// the gate lets it through without one. Looked up by name among the loaded packages and by a
// fixed list of files: nothing in the request becomes part of a path.
app.MapGet("/api/packages/{name}/{logo}", (string name, string logo, HttpContext context) =>
{
    if (packages.FirstOrDefault(p => p.Manifest.Name == name)?.LogoPath(logo) is not { } path) return Api.NotFound();

    // An SVG can carry scripts: it is served as an image that may not run anything.
    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    return Results.File(path, "image/svg+xml");
});

var changeLog = new ChangeLog(dataSource);
var changeLogApi = new ChangeLogApi(changeLog, documents, accounts, store, clock, translations);
changeLogApi.MapRoutes(app);
var documentsApi = new DocumentsApi(documents, store, setup, changeLog, changeLogApi, accounts, translations);
documentsApi.MapRoutes(app);

// The files people attach live in the data folder of the installation, never under what is served.
var attachments = new Attachments(dataSource, Path.Combine(dataPath, "attachments"), ordered, app.Logger);
await attachments.StartAsync();
app.Lifetime.ApplicationStopping.Register(attachments.Dispose);
app.Services.GetService<AttachmentsStarted>()?.Invoke(attachments);
new ConversationApi(documentsApi, store, new Comments(dataSource, ordered), attachments, accounts).MapRoutes(app);

if (isWindowsService)
    _ = DatabaseWatch.UntilGoneAsync(connectionString, DatabaseWatch.Every, () =>
    {
        app.Logger.LogCritical("The database has been away for a minute. OSME ends, so that Windows starts both again");
        Environment.Exit(1);
    }, app.Lifetime.ApplicationStopping);

// Unknown /api routes answer in the same shape as everything else.
app.Map("/api/{**rest}", () => Api.NotFound());

// Told to stop while it got ready, it does not start; but Windows has to hear that it stopped.
// Otherwise, for Windows it has fallen, and it is started again.
if (app.Lifetime.ApplicationStopping.IsCancellationRequested) await app.StopAsync();
else app.Run();

public partial class Program;
