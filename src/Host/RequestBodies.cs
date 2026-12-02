// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text.Json;
using Osme.Core.Documents;

namespace Osme.Host;

/// <summary>
/// What is asked of the body of every /api request before a route looks at it: that it is not
/// too large, and that none of its texts is one the database cannot keep
/// (change 0-2-1, decision 29).
/// </summary>
public static class RequestBodies
{
    public const int MaxBytes = 1024 * 1024;

    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    /// <summary>Before the gate: a body that says it is too large is refused without reading it, whoever sends it.</summary>
    public static void UseDeclaredLimit(WebApplication app) => app.Use(async (context, next) =>
    {
        // The upload of an attachment is the one route that takes more (change 0-3-3, decision 13).
        var limit = Uploads.IsUpload(context.Request) ? Uploads.MaxBodyBytes : MaxBytes;
        if (IsApi(context) && context.Request.ContentLength > limit) await TooLarge(context);
        else await next(context);
    });

    /// <summary>
    /// Behind the gate: reads the body, up to the limit, and leaves it for the route. A body that
    /// did not say its size is caught here.
    /// </summary>
    public static void UseLimitAndTexts(WebApplication app) => app.Use(async (context, next) =>
    {
        if (!IsApi(context))
        {
            await next(context);
            return;
        }

        var request = context.Request;
        // A file is never held whole in memory: the route reads it in pieces, and this stops it at its limit.
        if (Uploads.IsUpload(request))
        {
            request.Body = new LimitedBody(request.Body, Uploads.MaxBodyBytes);
            await next(context);
            return;
        }

        var body = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, context.RequestAborted)) > 0)
        {
            if (body.Length + read > MaxBytes)
            {
                await TooLarge(context);
                return;
            }
            body.Write(chunk, 0, read);
        }
        body.Position = 0;
        request.Body = body;

        if (request.HasJsonContentType() && body.Length > 0 && RefuseTexts(body.GetBuffer().AsMemory(0, (int)body.Length)) is { } refusal)
        {
            await refusal.ExecuteAsync(context);
            return;
        }
        await next(context);
    });

    private static bool IsApi(HttpContext context) => context.Request.Path.StartsWithSegments("/api");

    private static Task TooLarge(HttpContext context) =>
        Api.Fail(StatusCodes.Status413PayloadTooLarge, "body_too_large").ExecuteAsync(context);

    /// <summary>
    /// The refusal for a JSON object carrying, anywhere inside, a text with the null character or
    /// half a surrogate pair: PostgreSQL keeps neither. It names the field of the body the text
    /// came in. Null for anything else; what is not a JSON object is left for the route to refuse.
    /// </summary>
    private static IResult? RefuseTexts(ReadOnlyMemory<byte> json)
    {
        // The routes read the body as a stream, which skips a byte order mark; this must read what they read.
        if (json.Span.StartsWith(Utf8Bom)) json = json[Utf8Bom.Length..];

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;

            var errors = new List<FieldError>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                // A field cannot be named in the answer by a name that cannot be written.
                if (!IsStorable(property, out var name)) return AccessApi.InvalidBody();
                if (!AreTextsStorable(property.Value, out var isBodyValid)) errors.Add(new FieldError(name, DocumentValidator.InvalidFormat));
                if (!isBodyValid) return AccessApi.InvalidBody();
            }
            return errors.Count > 0 ? Api.Fail(StatusCodes.Status422UnprocessableEntity, "validation", errors) : null;
        }
    }

    /// <summary>Every text inside a value, at any depth. A name of a field that is no text makes the whole body invalid.</summary>
    private static bool AreTextsStorable(JsonElement value, out bool isBodyValid)
    {
        isBodyValid = true;
        var areStorable = true;
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return IsStorable(value);
            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                {
                    areStorable &= AreTextsStorable(item, out isBodyValid);
                    if (!isBodyValid) return false;
                }
                return areStorable;
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                {
                    isBodyValid = IsStorable(property, out _);
                    if (!isBodyValid) return false;
                    areStorable &= AreTextsStorable(property.Value, out isBodyValid);
                    if (!isBodyValid) return false;
                }
                return areStorable;
            default:
                return true;
        }
    }

    private static bool IsStorable(JsonElement text)
    {
        try
        {
            return IsStorable(text.GetString()!);
        }
        catch (InvalidOperationException)
        {
            // Half a surrogate pair, escaped or as bytes: there is no text to read.
            return false;
        }
    }

    private static bool IsStorable(JsonProperty property, out string name)
    {
        try
        {
            name = property.Name;
            return IsStorable(name);
        }
        catch (InvalidOperationException)
        {
            name = "";
            return false;
        }
    }

    private static bool IsStorable(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\0') return false;
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
            else if (char.IsSurrogate(text[i])) return false;
        }
        return true;
    }
}
