// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text.Json;
using Osme.Core.Access;
using Osme.Core.Documents;

namespace Osme.Host;

/// <summary>
/// The catalog of what can be granted and the roles that grant it, for whoever has the Roles
/// view (change 0-2-1, decisions 6 and 14).
/// </summary>
public sealed class RolesApi(
    Roles roles, PermissionCatalog catalog, AccessLog log,
    IReadOnlyDictionary<string, DocumentDescription>? documents = null, Translations? translations = null)
{
    public void MapRoutes(WebApplication app)
    {
        // The role editor is drawn from this: a new document shows up without touching the interface.
        app.MapGet("/api/permissions", (HttpContext context) =>
        {
            if (Refuse(context) is { } refusal) return refusal;
            var lang = RequestLanguage.Resolve(context.Request);
            var pkgs = translations is not null && documents is not null
                ? translations.TranslatePermissionPackages(catalog.Packages, documents, lang)
                : catalog.Packages;
            return Api.Ok(new { Core = PermissionCatalog.CoreViews, Packages = pkgs });
        });

        app.MapGet("/api/roles", async (HttpContext context, CancellationToken cancel) =>
            Refuse(context) ?? Api.Ok(await roles.ListAsync(cancel, RequestLanguage.Resolve(context.Request))));

        app.MapPost("/api/roles", async (HttpContext context, CancellationToken cancel) =>
        {
            if (Refuse(context) is { } refusal) return refusal;
            if (await AccessApi.ReadObjectAsync(context.Request, cancel) is not { } document) return AccessApi.InvalidBody();
            using (document)
            {
                var body = document.RootElement;
                if (!AccessApi.TryText(body, "name", out var name) || !TryGrants(body, out var grants)) return AccessApi.InvalidBody();
                var actor = AccessApi.ActorOf(context);
                var change = await roles.CreateAsync(name ?? "", grants ?? [], actor.Id, cancel, RequestLanguage.Resolve(context.Request));
                if (change.Role is { } created) log.Info("{Actor} created role '{Role}' ({Id})", actor.Username, created.Name, created.Id);
                return Answer(change, StatusCodes.Status201Created);
            }
        });

        app.MapPatch("/api/roles/{id}", async (string id, HttpContext context, CancellationToken cancel) =>
        {
            if (Refuse(context) is { } refusal) return refusal;
            if (!Guid.TryParse(id, out var roleId)) return Api.NotFound();
            if (await AccessApi.ReadObjectAsync(context.Request, cancel) is not { } document) return AccessApi.InvalidBody();
            using (document)
            {
                var body = document.RootElement;
                if (!AccessApi.TryText(body, "name", out var name) || !TryGrants(body, out var grants)
                    || !AccessApi.TryFlag(body, "is_active", out var isActive))
                    return AccessApi.InvalidBody();
                var actor = AccessApi.ActorOf(context);
                var change = await roles.UpdateAsync(roleId, name, grants, isActive, actor.Id, cancel, RequestLanguage.Resolve(context.Request));
                if (change.Role is { } changed) log.Info("{Actor} changed role '{Role}' ({Id})", actor.Username, change.StoredName, changed.Id);
                return Answer(change, StatusCodes.Status200OK);
            }
        });
    }

    private static IResult? Refuse(HttpContext context) => AccessApi.RefuseWithout(context, PermissionCatalog.Roles);

    private static IResult Answer(RoleChange change, int done) => change.Status switch
    {
        RoleChangeStatus.Done => Api.Ok(change.Role!, done),
        RoleChangeStatus.Invalid => Api.Fail(StatusCodes.Status422UnprocessableEntity, "validation", change.Errors),
        RoleChangeStatus.SystemRole => Api.Fail(StatusCodes.Status409Conflict, "system_role"),
        _ => Api.NotFound(),
    };

    private static bool TryGrants(JsonElement body, out List<Grant>? grants)
    {
        grants = null;
        if (!body.TryGetProperty("permissions", out var found)) return true;
        if (found.ValueKind != JsonValueKind.Array) return false;

        var read = new List<Grant>();
        foreach (var item in found.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !AccessApi.TryText(item, "key", out var key) || key is null) return false;
            // A scope that is missing or is not a text is refused later as an invalid scope, naming the permission.
            var scope = item.TryGetProperty("scope", out var given) && given.ValueKind == JsonValueKind.String ? given.GetString()! : "";
            read.Add(new Grant(key, scope));
        }
        grants = read;
        return true;
    }
}
