// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;
using Osme.Core.Access;
using Osme.Core.Packages;

namespace Osme.Host;

/// <summary>Who is calling: the session of the request and its account.</summary>
public sealed record Caller(Session Session, Account Account, string Token);

/// <summary>
/// The gate every /api request goes through, and the routes of the initial setup and of the
/// session (change 0-2-1, decisions 3, 12 and 13; change 0-2-2, decisions 5, 6, 18, 19 and 25).
/// </summary>
public sealed class AccessApi(
    InitialSetup setup, Sessions sessions, SignIn signIn, Accounts accounts, AccessLog log, Roles? roles = null)
{
    public const string CookieName = "__Host-osme_session";

    private const string SessionPath = "/api/session";
    private const string PasswordPath = "/api/session/password";
    private const string SetupPath = "/api/setup";
    private const string PackagesPath = "/api/packages";
    private static readonly object CallerKey = new();

    // A company never goes away, so a yes is remembered; a no is asked again.
    private volatile bool _isSetUp;

    public static Caller CallerOf(HttpContext context) =>
        context.Items[CallerKey] as Caller ?? throw new InvalidOperationException("This route runs behind the access gate.");

    /// <summary>For the routes of a view of the core: without the view the answer is "forbidden", with no data.</summary>
    public static IResult? RefuseWithout(HttpContext context, string view) =>
        CallerOf(context).Account.Can(view) ? null : Api.Fail(StatusCodes.Status403Forbidden, "forbidden");

    public static async Task<JsonDocument?> ReadObjectAsync(HttpRequest request, CancellationToken cancel)
    {
        try
        {
            var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancel);
            if (document.RootElement.ValueKind == JsonValueKind.Object) return document;
            document.Dispose();
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static IResult InvalidBody() => Api.Fail(StatusCodes.Status400BadRequest, "invalid_body");

    /// <summary>Who is acting, for the changes that record their author and for the log.</summary>
    public static Actor ActorOf(HttpContext context)
    {
        var account = CallerOf(context).Account;
        return new Actor(account.Id, account.Username);
    }

    // What is absent comes out as null; what is present with another type makes the body invalid.

    public static bool TryText(JsonElement body, string name, out string? value)
    {
        value = null;
        if (!body.TryGetProperty(name, out var found)) return true;
        if (found.ValueKind != JsonValueKind.String) return false;
        value = found.GetString();
        return true;
    }

    public static bool TryFlag(JsonElement body, string name, out bool? value)
    {
        value = null;
        if (!body.TryGetProperty(name, out var found)) return true;
        if (found.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return false;
        value = found.GetBoolean();
        return true;
    }

    /// <summary>Nothing under /api answers before this has let the request through.</summary>
    public void UseGate(WebApplication app) => app.Use(async (context, next) =>
    {
        var request = context.Request;
        if (!request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        var method = request.Method;
        var path = request.Path.Value!.TrimEnd('/');
        var reads = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);

        // Cross-site request forgery: a write must come from this server's own pages, as JSON.
        if (!reads)
        {
            if (!HasOwnOrigin(request))
            {
                await Api.Fail(StatusCodes.Status403Forbidden, "invalid_origin").ExecuteAsync(context);
                return;
            }
            // The upload of an attachment is the one write that is a form; it still has to come from here.
            if (!HttpMethods.IsDelete(method) && !request.HasJsonContentType() && !(Uploads.IsUpload(request) && request.HasFormContentType))
            {
                await Api.Fail(StatusCodes.Status400BadRequest, "invalid_body").ExecuteAsync(context);
                return;
            }
        }

        var isState = HttpMethods.IsGet(method) && Is(path, SessionPath);
        var isSignIn = HttpMethods.IsPost(method) && Is(path, SessionPath);
        var isSetup = HttpMethods.IsPost(method) && Is(path, SetupPath);

        // The screens before a session show the logo of a module: a logo needs no session and no company.
        if (HttpMethods.IsGet(method) && IsPackageLogo(path))
        {
            await next(context);
            return;
        }

        var isSignOut = HttpMethods.IsDelete(method) && Is(path, SessionPath);
        var isPasswordChange = HttpMethods.IsPost(method) && Is(path, PasswordPath);

        // Without a company the system account gets in, changes its password and does the initial
        // setup; nothing else answers, with a session or without one.
        if (!(isState || isSignIn || isSignOut || isPasswordChange || isSetup) && !await IsSetUpAsync(context.RequestAborted))
        {
            await Api.Fail(StatusCodes.Status409Conflict, "setup_required").ExecuteAsync(context);
            return;
        }

        // These two work without a session and look at it themselves.
        if (isState || isSignIn)
        {
            if (isSignIn)
            {
                // Too many sign-ins from one address: refused before reading who or with what.
                var address = CountedAs(context.Connection.RemoteIpAddress);
                if (!signIn.HasAttemptsLeft(address))
                {
                    await TooManyAttempts(context);
                    return;
                }
                // Its place in the line, and its attempt, are taken once its body is here.
                context.Items[LineKey] = () => signIn.TryCountAttempt(address);
            }
            await next(context);
            return;
        }

        if (await ResolveAsync(context) is not { } caller)
        {
            await Api.Fail(StatusCodes.Status401Unauthorized, "unauthenticated").ExecuteAsync(context);
            return;
        }

        // With a temporary password the only things left are leaving and changing it.
        if (caller.Account.MustChangePassword && !isSignOut && !isPasswordChange)
        {
            await Api.Fail(StatusCodes.Status403Forbidden, "password_change_required").ExecuteAsync(context);
            return;
        }

        context.Items[CallerKey] = caller;
        if (isPasswordChange) context.Items[LineKey] = () => true;
        await next(context);
    });

    /// <summary>
    /// How many sign-ins and changes of the own password may be under way at once: the ones
    /// computing and the ones waiting. Creating an account, a temporary password and the initial
    /// setup compute a password too and are not counted here: they ask for a session that may
    /// do it.
    /// </summary>
    public const int MaxCheckingPasswords = PasswordHasher.MaxAtOnce + PasswordHasher.MaxWaiting;

    private const string LineKey = "osme.line";
    private int _checkingPasswords;

    /// <summary>
    /// The line of the requests the gate marked: each holds a connection to the database from its
    /// first step to its last, wherever it waits, so only so many go on at once (change 0-2-1,
    /// decisions 31 and 32). It goes behind the reading of the body: a place is taken by a request
    /// that is whole, never by one still arriving, which could keep it for as long as it liked.
    /// The line is asked before the attempt is counted: whoever is turned away because of others
    /// does not spend one.
    /// </summary>
    public void UseLine(WebApplication app) => app.Use(async (context, next) =>
    {
        if (context.Items[LineKey] is not Func<bool> mayGoOn)
        {
            await next(context);
            return;
        }

        var hasPlace = Interlocked.Increment(ref _checkingPasswords) <= MaxCheckingPasswords;
        try
        {
            // Inside: whatever fails from here on, the place is given back.
            hasPlace = hasPlace && mayGoOn();
            if (hasPlace) await next(context);
        }
        finally
        {
            Interlocked.Decrement(ref _checkingPasswords);
        }
        // Said with its place already given back: a refusal holds nothing while it is written.
        if (!hasPlace) await TooManyAttempts(context);
    });

    private static Task TooManyAttempts(HttpContext context) =>
        Api.Fail(StatusCodes.Status429TooManyRequests, "too_many_attempts").ExecuteAsync(context);

    public void MapRoutes(WebApplication app)
    {
        app.MapGet(SessionPath, async (HttpContext context, CancellationToken cancel) =>
        {
            return await ResolveAsync(context) is { } caller
                ? Api.Ok(await SignedInAsync(caller.Account, RequestLanguage.Resolve(context.Request), cancel))
                : Api.Ok(await SignedOutAsync(cancel));
        });

        app.MapPost(SetupPath, async (HttpContext context, CancellationToken cancel) =>
        {
            // Behind the gate: there is a session, and its password is its own. Only the system
            // account does the setup, from whatever machine; then, whether there is one already.
            var caller = CallerOf(context);
            if (!caller.Account.IsSystem) return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");
            if (await IsSetUpAsync(cancel)) return SetupDone();
            if (await ReadObjectAsync(context.Request, cancel) is not { } document) return InvalidBody();
            using (document)
            {
                var body = document.RootElement;
                var result = await setup.RunAsync(
                    Text(body, "company_name"),
                    new PersonName(
                        Text(body, PersonName.GivenNameField), Text(body, PersonName.FirstSurnameField), Text(body, PersonName.SecondSurnameField)),
                    Text(body, "username"), Text(body, "password"), caller.Account.Id, cancel);
                if (result.Status == SetupStatus.AlreadyDone) return SetupDone();
                if (result.Status == SetupStatus.Invalid)
                    return Api.Fail(StatusCodes.Status422UnprocessableEntity, "validation", result.Errors);

                // The system account stays inside with the session it had; the person signs in with what was typed.
                _isSetUp = true;
                log.Info(
                    "initial setup done by {Actor}, {Username} is the administrator",
                    caller.Account.Username, UsernameRules.Normalize(Text(body, "username")));
                return Api.Ok(await SignedInAsync(caller.Account, RequestLanguage.Resolve(context.Request), cancel), StatusCodes.Status201Created);
            }
        });

        app.MapPost(SessionPath, async (HttpContext context, CancellationToken cancel) =>
        {
            if (await ReadObjectAsync(context.Request, cancel) is not { } document) return InvalidBody();
            using (document)
            {
                var body = document.RootElement;
                var from = context.Connection.RemoteIpAddress?.ToString();
                return await signIn.SignInAsync(Text(body, "username"), Text(body, "password"), from, cancel) is { } entered
                    ? await EnterAsync(context, entered.Token, entered.UserAccountId, StatusCodes.Status200OK, cancel)
                    : Api.Fail(StatusCodes.Status401Unauthorized, "invalid_credentials");
            }
        });

        app.MapDelete(SessionPath, async (HttpContext context, CancellationToken cancel) =>
        {
            await sessions.CloseAsync(CallerOf(context).Token, cancel);
            log.Info("signed out {Username}", CallerOf(context).Account.Username);
            context.Response.Cookies.Delete(CookieName, Cookie(maxAge: null));
            return Api.Ok(await SignedOutAsync(cancel));
        });

        app.MapPost(PasswordPath, async (HttpContext context, CancellationToken cancel) =>
        {
            if (await ReadObjectAsync(context.Request, cancel) is not { } document) return InvalidBody();
            using (document)
            {
                var body = document.RootElement;
                var caller = CallerOf(context);
                var errors = await accounts.ChangeOwnPasswordAsync(
                    caller.Account.Id, caller.Session.Id, Text(body, "current_password"), Text(body, "password"), cancel);
                return errors.Count > 0
                    ? Api.Fail(StatusCodes.Status422UnprocessableEntity, "validation", errors)
                    : Api.Ok(await SignedInAsync((await accounts.FindAsync(caller.Account.Id, cancel))!, RequestLanguage.Resolve(context.Request), cancel));
            }
        });
    }

    // The company of an installation does not change in this change, so its name is read once.
    private string? _companyName;

    /// <summary>Null while the initial setup has not been done.</summary>
    private async Task<object?> CompanyAsync(CancellationToken cancel) =>
        await IsSetUpAsync(cancel) ? new { Name = _companyName ??= await setup.CompanyNameAsync(cancel) ?? "" } : null;

    /// <summary>
    /// Nobody signed in: the sign-in screen says which company is being entered, and nothing else.
    /// Before the initial setup there is none to say, and nothing of the system account is said.
    /// </summary>
    private async Task<object> SignedOutAsync(CancellationToken cancel) =>
        await CompanyAsync(cancel) is { } company ? new { State = "signed_out", Company = company } : new { State = "signed_out" };

    private async Task<object> SignedInAsync(Account account, string lang, CancellationToken cancel)
    {
        var company = await CompanyAsync(cancel);
        var accountRoles = account.Roles;
        if (roles is not null && accountRoles.Count > 0)
        {
            var translated = (await roles.ListAsync(cancel, lang)).ToDictionary(r => r.Id, r => r.Name);
            accountRoles = [.. accountRoles.Select(r => translated.TryGetValue(r.Id, out var name) ? r with { Name = name } : r)];
        }
        return new
        {
            State = "signed_in",
            // Only the system account is ever inside without a company: what it has left to do is the initial setup.
            SetupRequired = company is null,
            Company = company,
            Account = new { account.Id, account.Username, account.Name, account.MustChangePassword, account.IsSystem },
            account.IsAdministrator,
            Roles = accountRoles,
            account.Permissions,
        };
    }

    private static IResult SetupDone() => Api.Fail(StatusCodes.Status409Conflict, "setup_done");

    private async Task<IResult> EnterAsync(HttpContext context, string token, Guid accountId, int status, CancellationToken cancel)
    {
        context.Response.Cookies.Append(CookieName, token, Cookie(Sessions.TotalLimit));
        return Api.Ok(await SignedInAsync((await accounts.FindAsync(accountId, cancel))!, RequestLanguage.Resolve(context.Request), cancel), status);
    }

    private static CookieOptions Cookie(TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        MaxAge = maxAge,
    };

    private async ValueTask<bool> IsSetUpAsync(CancellationToken cancel)
    {
        if (!_isSetUp && await setup.IsDoneAsync(cancel)) _isSetUp = true;
        return _isSetUp;
    }

    /// <summary>The open session of the request with its account, or null. A deactivated account has none.</summary>
    private async Task<Caller?> ResolveAsync(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(CookieName, out var token) || string.IsNullOrEmpty(token)) return null;
        if (await sessions.ResolveAsync(token, context.RequestAborted) is not { } session) return null;
        return await accounts.FindAsync(session.UserAccountId, context.RequestAborted) is { IsActive: true } account
            ? new Caller(session, account, token)
            : null;
    }

    /// <summary>
    /// What the attempts of an address are counted under. A machine gives itself as many IPv6
    /// addresses as it likes within its network, so the public ones count by their /64. Those of
    /// a local network count one by one, like an IPv4 one and the IPv4 one inside an IPv6 one:
    /// there every machine shares the /64, and one of them must not shut the rest out
    /// (change 0-2-1, decision 31).
    /// </summary>
    private static string? CountedAs(IPAddress? address)
    {
        if (address is null) return null;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6) return address.ToString();
        if (address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal || address.IsIPv6SiteLocal || IPAddress.IsLoopback(address))
            return new IPAddress(address.GetAddressBytes()).ToString(); // without the interface it came through

        var bytes = address.GetAddressBytes();
        bytes.AsSpan(8).Clear();
        return new IPAddress(bytes) + "/64";
    }

    private static bool HasOwnOrigin(HttpRequest request) =>
        request.Headers.Origin is { Count: 1 } origin
        && string.Equals(origin[0], $"{request.Scheme}://{request.Host.Value}", StringComparison.OrdinalIgnoreCase);

    private static bool Is(string path, string route) => string.Equals(path, route, StringComparison.OrdinalIgnoreCase);

    /// <summary>`/api/packages/{name}/logo` or `/logo-dark`, and nothing else under the packages.</summary>
    private static bool IsPackageLogo(string path)
    {
        var parts = path.Split('/');
        return parts.Length == 5 && Is($"/{parts[1]}/{parts[2]}", PackagesPath) && LoadedPackage.LogoFiles.ContainsKey(parts[4]);
    }

    /// <summary>A text of the body; whatever is missing or is not a text counts as empty.</summary>
    private static string Text(JsonElement body, string name) =>
        body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
}
