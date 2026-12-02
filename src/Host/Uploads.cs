// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using Osme.Core.Documents;

namespace Osme.Host;

/// <summary>Thrown by the body of an upload when it brings more than the route takes.</summary>
public sealed class BodyTooLargeException : IOException;

/// <summary>
/// Thrown when the file of an upload cannot be written or read back: a failure of the server and
/// its disk, never of what was sent. It is not an <see cref="IOException"/> on purpose, so that
/// nobody takes it for a body badly made.
/// </summary>
public sealed class StorageFailedException(Exception inner) : Exception("The file of an upload could not be kept on disk.", inner);

/// <summary>What a received form turned out to be: a file ready to keep, or why not.</summary>
public sealed record Upload(ReceivedFile? File, string? Refusal = null, bool IsMalformed = false);

/// <summary>
/// The one route of the API that takes a file: one per request, in a form, up to
/// <see cref="AttachmentRules.MaxFileBytes"/> plus a margin for the form around it. The file is
/// written in pieces as it arrives, never whole in memory, and reading stops at the limit
/// (change 0-3-3, decisions 13 and 21).
/// </summary>
public static partial class Uploads
{
    /// <summary>The file, and one megabyte for the form that wraps it.</summary>
    public const int MaxBodyBytes = AttachmentRules.MaxFileBytes + 1024 * 1024;

    /// <summary>Whether the request is the upload of an attachment: the only one that may go over the limit of the API.</summary>
    public static bool IsUpload(HttpRequest request) =>
        HttpMethods.IsPost(request.Method) && UploadPath().IsMatch(request.Path.Value ?? "");

    [GeneratedRegex(@"\A/api/docs/[^/]+/[^/]+/attachments/?\z", RegexOptions.IgnoreCase)]
    private static partial Regex UploadPath();

    /// <summary>
    /// Reads the form and leaves its file, checked, under a temporary name. Whatever it returns
    /// or throws, no temporary file stays behind unless a file ready to keep is returned.
    /// </summary>
    public static async Task<Upload> ReceiveAsync(HttpRequest request, Func<string> newTemporaryPath, CancellationToken cancel)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var type)
            || !type.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase)
            || HeaderUtilities.RemoveQuotes(type.Boundary).Value is not { Length: > 0 and <= 70 } boundary)
            return new Upload(null, IsMalformed: true);

        Upload? received = null;
        try
        {
            var reader = new MultipartReader(boundary, request.Body);
            while (await reader.ReadNextSectionAsync(cancel) is { } section)
            {
                if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
                    || !disposition.DispositionType.Equals("form-data"))
                    return Malformed(ref received);

                var hasFile = disposition.FileNameStar.HasValue || disposition.FileName.HasValue;
                if (!hasFile)
                {
                    // A plain field of the form says nothing here; the limit of the body bounds it.
                    await section.Body.CopyToAsync(Stream.Null, cancel);
                    continue;
                }
                // One file per request.
                if (received is not null) return Malformed(ref received);

                var name = (disposition.FileNameStar.HasValue ? disposition.FileNameStar : HeaderUtilities.RemoveQuotes(disposition.FileName)).Value;
                received = await ReceiveFileAsync(section.Body, name, newTemporaryPath(), cancel);
                // A refused file is not read to its end, nor is what comes after it.
                if (received.File is null) return received;
            }
            return received ?? new Upload(null, IsMalformed: true);
        }
        catch (Exception failure)
        {
            // Broken in the middle, too large, abandoned or anything else: nothing of it is kept,
            // also when the file had already arrived whole and what failed came after it.
            Discard(received);
            // A form that does not end where it says is a body that cannot be read. A disk that
            // does not take the file is not that: it comes as another failure, and goes on.
            if (failure is InvalidDataException or (IOException and not BodyTooLargeException)) return new Upload(null, IsMalformed: true);
            throw;
        }
    }

    private static Upload Malformed(ref Upload? received)
    {
        Discard(received);
        return new Upload(null, IsMalformed: true);
    }

    private static void Discard(Upload? received)
    {
        if (received?.File is { } file) File.Delete(file.TemporaryPath);
    }

    /// <summary>Something done with the disk of the server: what fails there is not a failure of the request.</summary>
    private static T OnDisk<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        catch (IOException failure)
        {
            throw new StorageFailedException(failure);
        }
    }

    private static async Task<Upload> ReceiveFileAsync(Stream body, string? name, string temporaryPath, CancellationToken cancel)
    {
        // Before reading a byte: a name that is no name, or a kind that is not taken.
        if (AttachmentRules.RefusalOfName(name) is { } refusal) return new Upload(null, refusal);

        var isText = AttachmentRules.IsText(name!);
        var hasNull = false;
        long size = 0;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        // Before the try: if it cannot even be created there is nothing to clear, and clearing would hide why.
        var file = OnDisk(() => new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true));
        try
        {
            await using (file)
            {
                var chunk = new byte[81920];
                int read;
                while ((read = await body.ReadAsync(chunk, cancel)) > 0)
                {
                    size += read;
                    if (size > AttachmentRules.MaxFileBytes) break;
                    hasNull |= isText && chunk.AsSpan(0, read).Contains((byte)0);
                    hash.AppendData(chunk, 0, read);
                    try
                    {
                        await file.WriteAsync(chunk.AsMemory(0, read), cancel);
                    }
                    catch (IOException failure)
                    {
                        throw new StorageFailedException(failure);
                    }
                }
                // What a small file wrote is still in memory: it reaches the disk here, and a full
                // disk says so here, not when the file is closed.
                try
                {
                    await file.FlushAsync(cancel);
                }
                catch (IOException failure)
                {
                    throw new StorageFailedException(failure);
                }
            }

            var problem = size > AttachmentRules.MaxFileBytes ? AttachmentRules.TooLarge
                : size == 0 ? AttachmentRules.Empty
                : hasNull || !OnDisk(() => AttachmentRules.HasContentOf(name!, temporaryPath)) ? AttachmentRules.ContentMismatch
                : null;
            if (problem is null)
                return new Upload(new ReceivedFile(
                    temporaryPath, name!, AttachmentRules.ContentTypeOf(name!), size, Convert.ToHexStringLower(hash.GetHashAndReset())));

            File.Delete(temporaryPath);
            return new Upload(null, problem);
        }
        catch
        {
            File.Delete(temporaryPath);
            throw;
        }
    }
}

/// <summary>The body of an upload: it lets through what the route takes and not one byte more.</summary>
public sealed class LimitedBody(Stream inner, long limit) : Stream
{
    private long _read;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => _read; set => throw new NotSupportedException(); }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancel = default)
    {
        var read = await inner.ReadAsync(buffer, cancel);
        if ((_read += read) > limit) throw new BodyTooLargeException();
        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancel) =>
        ReadAsync(buffer.AsMemory(offset, count), cancel).AsTask();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("The body of an upload is read asynchronously.");
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
