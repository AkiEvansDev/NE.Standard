using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using NE.Standard.UI.Application;
using NE.Standard.UI.Files;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Sessions;

namespace NE.Standard.UI.Server.Hosting;

/// <summary>
/// The HTTP half of file transfer: a multipart upload endpoint and a single-use download endpoint.
/// </summary>
internal static partial class WebFileEndpoints
{
    private static partial class Log
    {
        [LoggerMessage(EventId = 1, Level = LogLevel.Debug, Message = "Stored an upload of {Count} file(s), {Bytes} bytes, in {ElapsedMs:F1} ms.")]
        public static partial void Uploaded(ILogger logger, int count, long bytes, double elapsedMs);

        [LoggerMessage(EventId = 2, Level = LogLevel.Debug, Message = "Serving a download of {Bytes} bytes.")]
        public static partial void Downloading(ILogger logger, long bytes);

        [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "Uploads reached the process-wide limit of {Limit} bytes (UIFileOptions.MaxUploadBytesTotal); uploads are refused until the store lets some go. Refusals in this burst are not logged again.")]
        public static partial void TotalReached(ILogger logger, long limit);
    }

    public const string Prefix = "/_ne/files";

    /// <summary>What a multipart body carries beyond its files — boundaries and part headers — allowed over their sizes.</summary>
    private const long MultipartOverheadBytes = 1024 * 1024;

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        _ = endpoints.MapPost($"{Prefix}/upload", UploadAsync).DisableAntiforgery();
        _ = endpoints.MapGet($"{Prefix}/selection/{{selectionId}}", SelectionAsync);
        _ = endpoints.MapGet($"{Prefix}/upload/{{fileId}}", UploadedAsync);
        _ = endpoints.MapGet($"{Prefix}/{{token}}", DownloadAsync);
    }

    internal readonly record struct LocalUploadCandidate(string Path, string? Name, string? ContentType);

    internal readonly record struct LocalUploadOutcome(bool Handled, string? SelectionId = null, string? Error = null);

    /// <summary>
    /// Registers local disk files directly into <see cref="IUIFileStore"/> without copying file bytes, charging only entry metadata overhead against upload allowances.
    /// </summary>
    internal static async Task<LocalUploadOutcome> RegisterLocalUploadsAsync(IServiceProvider services, string sessionId, IReadOnlyList<LocalUploadCandidate> candidates, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentNullException.ThrowIfNull(candidates);

        UIApplication application = services.GetRequiredService<UIApplication>();
        UIFileOptions limits = application.Files;

        if (candidates.Count > limits.MaxFilesPerSelection)
            return new LocalUploadOutcome(Handled: true, Error: $"A selection carries at most {limits.MaxFilesPerSelection} files.");

        IUIFileStore store = services.GetRequiredService<IUIFileStore>();
        WebSessionAllowance allowance = services.GetRequiredService<WebSessionAllowance>();
        ILoggerFactory? loggerFactory = services.GetService<ILoggerFactory>();
        using WebSessionAllowance.Claim claim = allowance.Open(sessionId, limits.MaxUploadBytesPerSession, limits.MaxUploadBytesTotal ?? 0);
        var tracksTotalInStore = await HoldStoredBytesAsync(allowance, claim, store, limits, sessionId, cancellationToken).ConfigureAwait(false);

        var selectionId = Guid.NewGuid().ToString("N");
        var totalBytes = 0L;
        var registeredCount = 0;
        var committed = false;

        try
        {
            for (var i = 0; i < candidates.Count; i++)
            {
                LocalUploadCandidate candidate = candidates[i];
                if (!TryProbeLocalFile(candidate.Path, out var fullPath, out var fileLength))
                    return new LocalUploadOutcome(Handled: false);

                if (fileLength > limits.MaxFileSize)
                    return new LocalUploadOutcome(Handled: true, Error: $"A file may be at most {limits.MaxFileSize} bytes.");

                var fileName = ReduceFileName(candidate.Name) ?? ReduceFileName(Path.GetFileName(fullPath)) ?? "upload";

                // Zero-copy local files leave bytes on the user's disk, so only metadata overhead is charged (matching FileSystemUIFileStore.RegisterLocalUploadAsync).
                if (!claim.TryReserve(UIAllowanceCharge.Overhead(fileName)))
                    return new LocalUploadOutcome(Handled: true, Error: FullMessage(claim.TotalRefused, limits, allowance, loggerFactory));

                var contentType = string.IsNullOrWhiteSpace(candidate.ContentType) ? null : candidate.ContentType;
                UIUploadFile uploaded = await store
                    .RegisterLocalUploadAsync(sessionId, selectionId, fullPath, fileName, contentType, cancellationToken)
                    .ConfigureAwait(false);

                registeredCount++;
                totalBytes += uploaded.Size;
            }

            claim.Commit(tracksTotalInStore ? null : DateTime.UtcNow - limits.UploadRetention - limits.CleanupInterval);
            committed = true;
        }
        finally
        {
            if (!committed && registeredCount > 0)
                await store.RemoveSelectionAsync(sessionId, selectionId, CancellationToken.None).ConfigureAwait(false);
        }

        services.GetService<WebUIMetrics>()?.FileUploaded(totalBytes);
        return new LocalUploadOutcome(Handled: true, SelectionId: selectionId);
    }

    private static async Task<bool> HoldStoredBytesAsync(WebSessionAllowance allowance, WebSessionAllowance.Claim claim, IUIFileStore store, UIFileOptions limits, string sessionId, CancellationToken cancellationToken)
    {
        var sessionBytes = await store.GetUploadedBytesAsync(sessionId, cancellationToken).ConfigureAwait(false);
        var reportedTotalBytes = await store.GetTotalUploadedBytesAsync(cancellationToken).ConfigureAwait(false);
        var totalBytes = reportedTotalBytes ?? allowance.CommittedSince(DateTime.UtcNow - limits.UploadRetention - limits.CleanupInterval);

        claim.HoldElsewhere(sessionBytes, totalBytes);
        return reportedTotalBytes is not null;
    }

    private static bool TryProbeLocalFile(string? path, out string fullPath, out long length)
    {
        fullPath = string.Empty;
        length = 0;

        if (string.IsNullOrWhiteSpace(path))
            return false;

        try
        {
            fullPath = Path.GetFullPath(path);
            using FileStream probe = new(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan);
            length = probe.Length;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Reads a multipart body one part at a time, so an oversized file is refused while it is still arriving
    /// rather than after it has been buffered.
    /// </summary>
    private static async Task<IResult> UploadAsync(
        HttpContext http,
        [FromServices] UIApplication application,
        [FromServices] IUIFileStore store,
        [FromServices] WebSessionAllowance uploads,
        [FromServices] WebUIMetrics metrics,
        [FromServices] ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();

        if (WebRequestGuards.IsCrossSiteRequest(http))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        // No session, no upload: an unscoped file is readable by any client. And none from a session the app's default policy
        // wouldn't let act, or an anonymous client could fill the store.
        var sessionId = await ResolveSessionAsync(http, cancellationToken).ConfigureAwait(false);

        if (sessionId is null)
            return Results.Unauthorized();

        if (!MediaTypeHeaderValue.TryParse(http.Request.ContentType, out MediaTypeHeaderValue? contentType)
            || !contentType.MediaType.HasValue
            || !contentType.MediaType.Value.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase))
        {
            return Results.BadRequest("Expected a multipart request.");
        }

        var boundary = HeaderUtilities.RemoveQuotes(contentType.Boundary).Value;

        if (string.IsNullOrWhiteSpace(boundary))
            return Results.BadRequest("Multipart boundary is missing.");

        UIFileOptions limits = application.Files;

        // Bytes count as they arrive, against what the session holds and what its other uploads are still sending, so parallel
        // requests share the allowance rather than each reading it whole; and against what every session holds and sends.
        using WebSessionAllowance.Claim claim = uploads.Open(sessionId, limits.MaxUploadBytesPerSession, limits.MaxUploadBytesTotal ?? 0);
        var tracksTotalInStore = await HoldStoredBytesAsync(uploads, claim, store, limits, sessionId, cancellationToken).ConfigureAwait(false);

        var remaining = claim.Remaining;

        if (remaining <= 0)
            return Full(claim.TotalIsTighter, limits, uploads, loggerFactory);

        // Kestrel's own limit, 30 MB by default, sits below a file the options allow and fails the read with an exception rather
        // than the 413 below; raised to what this request may carry at most, the limits a client meets are the ones here.
        IHttpMaxRequestBodySizeFeature? bodyLimit = http.Features.Get<IHttpMaxRequestBodySizeFeature>();

        if (bodyLimit is { IsReadOnly: false })
            bodyLimit.MaxRequestBodySize = Math.Min(remaining, SelectionBytes(limits)) + MultipartOverheadBytes;

        var selectionId = Guid.NewGuid().ToString("N");
        List<UIUploadFile> files = [];
        var answered = false;

        try
        {
            MultipartReader reader = new(boundary, http.Request.Body);

            for (MultipartSection? section = await reader.ReadNextSectionAsync(cancellationToken).ConfigureAwait(false);
                section is not null;
                section = await reader.ReadNextSectionAsync(cancellationToken).ConfigureAwait(false))
            {
                if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out ContentDispositionHeaderValue? disposition)
                    || !disposition.FileName.HasValue)
                {
                    continue;
                }

                if (files.Count == limits.MaxFilesPerSelection)
                    return Results.BadRequest($"A selection carries at most {limits.MaxFilesPerSelection} files.");

                var fileName = ReduceFileName(HeaderUtilities.RemoveQuotes(disposition.FileName).Value);

                if (string.IsNullOrWhiteSpace(fileName))
                    continue;

                // Claimed before the file is created: an empty file with a long name is an entry in memory and one on disk all the same.
                if (!claim.TryReserve(UIAllowanceCharge.Overhead(fileName)))
                    return Full(claim.TotalRefused, limits, uploads, loggerFactory);

                using WebRequestGuards.LimitedStream limited = new(section.Body, limits.MaxFileSize, claim);

                UIUploadFile file;

                try
                {
                    file = await store
                        .SaveUploadAsync(sessionId, selectionId, fileName, section.ContentType, limited, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (Exception exception) when (limited.LimitExceeded && exception is not OperationCanceledException)
                {
                    // Told by the stream, not by the exception's type: a store's own failure is its error, not a size limit.
                    return limited.AllowanceSpent
                        ? Full(claim.TotalRefused, limits, uploads, loggerFactory)
                        : WebRequestGuards.TooLarge($"A file may be at most {limits.MaxFileSize} bytes.");
                }

                files.Add(file);
            }

            if (files.Count == 0)
                return Results.BadRequest("The request carried no files.");

            // Handed on once the whole selection is kept, not per file: a selection refused part-way takes its files back out of
            // the store, and bytes committed for them would count against the process-wide limit for the whole retention. Until
            // then a claim opened beside this one counts a stored file twice, which only holds it back.
            claim.Commit(tracksTotalInStore ? null : DateTime.UtcNow - limits.UploadRetention - limits.CleanupInterval);
            answered = true;

            long bytes = 0;

            foreach (UIUploadFile file in files)
                bytes += file.Size;

            TimeSpan elapsed = Stopwatch.GetElapsedTime(started);
            ILogger logger = loggerFactory.CreateLogger(typeof(WebFileEndpoints));

            metrics.FileUploaded(bytes);
            Log.Uploaded(logger, files.Count, bytes, elapsed.TotalMilliseconds);

            return Results.Ok(DescribeSelection(selectionId, files));
        }
        finally
        {
            // A selection that failed part-way was never answered, so nothing can name its files: they go now, not at the sweep.
            if (!answered && files.Count > 0)
                await store.RemoveSelectionAsync(sessionId, selectionId, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The session the request presents and the default policy admits, or <see langword="null"/>.
    /// </summary>
    private static async Task<string?> ResolveSessionAsync(HttpContext http, CancellationToken cancellationToken)
    {
        UserSessionState? session = await http.GetAuthorizedUISessionAsync(cancellationToken).ConfigureAwait(false);

        return session?.SessionId;
    }

    /// <summary>The session's limit or the process's, whichever the upload met; the process's is reported once a burst.</summary>
    private static IResult Full(bool total, UIFileOptions limits, WebSessionAllowance uploads, ILoggerFactory loggerFactory)
        => WebRequestGuards.TooLarge(FullMessage(total, limits, uploads, loggerFactory));

    private static string FullMessage(bool total, UIFileOptions limits, WebSessionAllowance uploads, ILoggerFactory? loggerFactory)
    {
        if (!total)
            return $"A session may hold at most {limits.MaxUploadBytesPerSession} bytes of uploads at once.";

        if (uploads.ReportTotalReached() && loggerFactory is not null)
            Log.TotalReached(loggerFactory.CreateLogger(typeof(WebFileEndpoints)), limits.MaxUploadBytesTotal ?? 0);

        return "The server holds as many uploads as it may; try again later.";
    }

    // Saturated rather than multiplied blind: a limit set as high as it goes must not wrap to a negative body size.
    private static long SelectionBytes(UIFileOptions limits)
        => limits.MaxFileSize > long.MaxValue / limits.MaxFilesPerSelection ? long.MaxValue - MultipartOverheadBytes : limits.MaxFileSize * limits.MaxFilesPerSelection;

    /// <summary>The longest file name kept, in characters: what common file systems take for one name.</summary>
    private const int MaxFileNameLength = 255;

    /// <summary>
    /// The name a client gave a file, cut to a name alone: its last segment after a <c>/</c> or a <c>\</c>, no control characters, at
    /// most <see cref="MaxFileNameLength"/> characters; null where nothing is left.
    /// </summary>
    /// <remarks>Still the client's text: an application shows it, and never builds a path from it.</remarks>
    internal static string? ReduceFileName(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName))
            return null;

        var name = fileName[(fileName.AsSpan().LastIndexOfAny('/', '\\') + 1)..];

        if (name.AsSpan().ContainsAnyInRange('\0', '\u001f') || name.AsSpan().ContainsAnyInRange('\u007f', '\u009f'))
            name = string.Concat(name.Where(static character => !char.IsControl(character)));

        if (name.Length > MaxFileNameLength)
            name = name[..(char.IsHighSurrogate(name[MaxFileNameLength - 1]) ? MaxFileNameLength - 1 : MaxFileNameLength)];

        return string.IsNullOrWhiteSpace(name) || name is "." or ".." ? null : name;
    }

    /// <summary>A selection as the upload answers it and the read-back repeats it: its id and each file's id, name, type and size.</summary>
    private static object DescribeSelection(string selectionId, IReadOnlyList<UIUploadFile> files)
    {
        var described = new object[files.Count];

        for (var i = 0; i < files.Count; i++)
        {
            UIUploadFile file = files[i];

            described[i] = new
            {
                fileId = file.FileId,
                fileName = file.FileName,
                contentType = file.ContentType,
                size = file.Size
            };
        }

        return new { selectionId, files = described };
    }

    /// <summary>
    /// What a selection of this session holds, for a page drawing what its controller still names — a shelf after a reload or a
    /// switch; no files once the store no longer holds it, which the page takes as the selection gone.
    /// </summary>
    private static async Task<IResult> SelectionAsync(HttpContext http, string selectionId, [FromServices] IUIFileStore store, CancellationToken cancellationToken)
    {
        if (WebRequestGuards.IsCrossSiteRequest(http))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        var sessionId = await ResolveSessionAsync(http, cancellationToken).ConfigureAwait(false);

        if (sessionId is null)
            return Results.Unauthorized();

        // Gone, unknown and another session's alike answer no files: whether an id exists is not told to a session that does not
        // hold it. An empty answer rather than a 404, which the browser would print as a failure on every expired upload. A blank id
        // names nothing, and the store refuses one.
        IReadOnlyList<UIUploadFile> files = string.IsNullOrWhiteSpace(selectionId) ? [] : await store.GetSelectionAsync(sessionId, selectionId, cancellationToken).ConfigureAwait(false);

        http.Response.Headers.CacheControl = "no-store";

        return Results.Ok(DescribeSelection(selectionId, files));
    }

    /// <summary>
    /// One upload of this session, read as often as the page asks — the thumbnail a shelf draws again — unlike a staged download,
    /// which a fetch takes.
    /// </summary>
    private static async Task<IResult> UploadedAsync(
        HttpContext http,
        string fileId,
        [FromServices] IUIFileStore store,
        [FromServices] IOptions<UIServerEndpointOptions> options,
        CancellationToken cancellationToken)
    {
        if (WebRequestGuards.IsCrossSiteRequest(http))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        var sessionId = await ResolveSessionAsync(http, cancellationToken).ConfigureAwait(false);

        if (sessionId is null)
            return Results.Unauthorized();

        if (string.IsNullOrWhiteSpace(fileId))
            return Results.NotFound();

        UIUploadFile? file;
        Stream? content;

        try
        {
            file = await store.GetUploadAsync(sessionId, fileId, cancellationToken).ConfigureAwait(false);
            content = file is null ? null : await store.OpenUploadAsync(sessionId, fileId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Results.NotFound();
        }

        if (file is null || content is null)
            return Results.NotFound();

        http.Response.RegisterForDispose(content);

        var contentType = string.IsNullOrEmpty(file.ContentType) ? "application/octet-stream" : file.ContentType;

        // Private to this browser session and immutable for its random file id: keeps shelf previews in memory cache without shared storage.
        http.Response.Headers.CacheControl = "private, max-age=300, immutable";

        contentType = WebInertContent.Apply(http.Response, contentType, options.Value.InlinePassiveContent);

        return Results.Stream(content, contentType);
    }

    private static async Task<IResult> DownloadAsync(
        HttpContext http,
        string token,
        [FromServices] IUIFileStore store,
        [FromServices] WebUIMetrics metrics,
        [FromServices] ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (WebRequestGuards.IsCrossSiteRequest(http))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        var sessionId = await ResolveSessionAsync(http, cancellationToken).ConfigureAwait(false);

        if (sessionId is null)
            return Results.Unauthorized();

        UIStagedDownload? staged = await store.TakeDownloadAsync(sessionId, token, cancellationToken).ConfigureAwait(false);

        // Not found rather than forbidden: telling a caller a token exists but isn't theirs is telling them it exists.
        if (staged is null)
            return Results.NotFound();

        http.Response.RegisterForDispose(staged);

        // One fetch of one session's file: nothing between here and the browser may keep a copy.
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
        {
            FileNameStar = staged.FileName
        }.ToString();

        // Saved, never shown: the option that shows a passive type inline has nothing to relax here.
        var contentType = WebInertContent.Apply(http.Response, staged.ContentType, inlinePassive: false);
        ILogger logger = loggerFactory.CreateLogger(typeof(WebFileEndpoints));

        if (staged.WriteToAsync is not null)
        {
            return Results.Stream(
                async output =>
                {
                    var streamedBytes = await staged.WriteBoundedToAsync(output, http.RequestAborted).ConfigureAwait(false);
                    await output.FlushAsync(http.RequestAborted).ConfigureAwait(false);
                    metrics.FileDownloaded(streamedBytes);
                    Log.Downloading(logger, streamedBytes);
                },
                contentType
            );
        }

        // A stream that cannot say its length is counted as nothing rather than read twice.
        var bytes = staged.Content.CanSeek ? staged.Content.Length : 0;

        metrics.FileDownloaded(bytes);
        Log.Downloading(logger, bytes);

        return Results.Stream(staged.Content, contentType);
    }
}
