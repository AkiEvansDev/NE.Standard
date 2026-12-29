using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace NE.Standard.UI.Shell.Files;

/// <summary>Holds file content between the transfer and the code that reads it.</summary>
/// <remarks>
/// Every operation is scoped to a session, and a file id alone must never be enough to read a file — an implementation
/// that ignores <c>sessionId</c> is broken.
/// </remarks>
public interface IUIFileStore
{
    /// <summary>
    /// Stores one uploaded file and issues its id.
    /// </summary>
    Task<UIUploadFile> SaveUploadAsync(string sessionId, string selectionId, string fileName, string? contentType, Stream content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Registers an existing local read-only file as an upload for <paramref name="sessionId"/> without copying its bytes when the store supports local references.
    /// </summary>
    async Task<UIUploadFile> RegisterLocalUploadAsync(string sessionId, string selectionId, string localFilePath, string? fileName = null, string? contentType = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localFilePath);

        var resolvedName = string.IsNullOrWhiteSpace(fileName) ? Path.GetFileName(localFilePath) : fileName;
        FileStream stream = new(localFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);

        await using (stream.ConfigureAwait(false))
            return await SaveUploadAsync(sessionId, selectionId, resolvedName, contentType, stream, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>How many bytes of uploads the session holds now — what <c>UIFileOptions.MaxUploadBytesPerSession</c> is checked against.</summary>
    /// <remarks>A store that does not count answers zero, and the per-session limit then holds nothing back.</remarks>
    Task<long> GetUploadedBytesAsync(string sessionId, CancellationToken cancellationToken = default)
        => Task.FromResult(0L);

    /// <summary>How many bytes of uploads every session together holds now, or <see langword="null"/> when the store does not track a process-wide total.</summary>
    ValueTask<long?> GetTotalUploadedBytesAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult<long?>(null);

    /// <summary>
    /// Reads back the metadata of a stored selection, or an empty list when the session has no such selection.
    /// </summary>
    Task<IReadOnlyList<UIUploadFile>> GetSelectionAsync(string sessionId, string selectionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the metadata of one stored upload, or <see langword="null"/> when this session has no such file.
    /// </summary>
    Task<UIUploadFile?> GetUploadAsync(string sessionId, string fileId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a stored upload for reading, or <see langword="null"/> when this session has no such file.
    /// </summary>
    Task<Stream?> OpenUploadAsync(string sessionId, string fileId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stages content for the client to fetch and issues the one-time token that identifies it.
    /// </summary>
    Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stages a streaming download producer so content is generated directly into the destination stream when fetched or delivered.
    /// </summary>
    Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Func<Stream, CancellationToken, ValueTask> writeAsync, CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes a staged download, removing it so the token cannot be replayed. Null when the token is unknown to
    /// this session.
    /// </summary>
    Task<UIStagedDownload?> TakeDownloadAsync(string sessionId, string token, CancellationToken cancellationToken = default);

    /// <summary>
    /// Claims a staged download so its metadata can be inspected (for example, to populate a save dialog) while holding it out of TTL
    /// sweeps until it is either delivered to disk via <see cref="UIClaimedDownload.DeliverToAsync"/> or cleaned up on disposal.
    /// </summary>
    async Task<UIClaimedDownload?> ClaimDownloadAsync(string sessionId, string token, CancellationToken cancellationToken = default)
    {
        UIStagedDownload? staged = await TakeDownloadAsync(sessionId, token, cancellationToken).ConfigureAwait(false);
        return staged is null ? null : UIClaimedDownload.FromStagedDownload(staged);
    }

    /// <summary>
    /// Takes a staged download and delivers it directly to <paramref name="destinationPath"/> on disk (moving a staged temp file or invoking its producer in place).
    /// </summary>
    async Task<bool> TryDeliverDownloadAsync(string sessionId, string token, string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        UIClaimedDownload? claimed = await ClaimDownloadAsync(sessionId, token, cancellationToken).ConfigureAwait(false);
        if (claimed is null)
            return false;

        await using (claimed.ConfigureAwait(false))
            return (await claimed.DeliverToAsync(destinationPath, cancellationToken).ConfigureAwait(false)).Delivered;
    }

    /// <summary>
    /// Removes every file of a selection — what an upload that failed part-way had already saved.
    /// </summary>
    Task RemoveSelectionAsync(string sessionId, string selectionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes everything held for a session — called when the session goes away.
    /// </summary>
    Task RemoveSessionAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves everything held for a session to the id it was replaced by at sign-in, so a file picked before signing in stays the reader's.
    /// </summary>
    Task MoveSessionAsync(string fromSessionId, string toSessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes staged content older than the given retention, returning how many entries went.
    /// </summary>
    Task<int> CleanupAsync(DateTime utcNow, TimeSpan uploadRetention, TimeSpan downloadRetention, CancellationToken cancellationToken = default);
}

/// <summary>
/// A staged download claimed from an <see cref="IUIFileStore"/> for direct delivery to disk or deterministic cleanup if cancelled.
/// </summary>
public sealed class UIClaimedDownload : IAsyncDisposable, IDisposable
{
    private readonly Func<string, CancellationToken, Task<(bool Delivered, long BytesWritten)>> _deliverAsync;
    private readonly Func<ValueTask> _discardAsync;
    private int _completed;

    /// <summary>Initializes a claimed download handle.</summary>
    public UIClaimedDownload(string fileName, string contentType, Func<string, CancellationToken, Task<(bool Delivered, long BytesWritten)>> deliverAsync, Func<ValueTask> discardAsync)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentNullException.ThrowIfNull(deliverAsync);
        ArgumentNullException.ThrowIfNull(discardAsync);

        FileName = fileName;
        ContentType = contentType;
        _deliverAsync = deliverAsync;
        _discardAsync = discardAsync;
    }

    /// <summary>Gets the file name offered to the client.</summary>
    public string FileName { get; }

    /// <summary>Gets the content type served.</summary>
    public string ContentType { get; }

    /// <summary>Delivers the claimed download to <paramref name="destinationPath"/> once.</summary>
    public Task<(bool Delivered, long BytesWritten)> DeliverToAsync(string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        if (Interlocked.Exchange(ref _completed, 1) != 0)
            throw new InvalidOperationException("Claimed download has already been delivered or disposed.");

        return _deliverAsync(destinationPath, cancellationToken);
    }

    /// <summary>Wraps a stream-based <see cref="UIStagedDownload"/> into a <see cref="UIClaimedDownload"/> fallback.</summary>
    public static UIClaimedDownload FromStagedDownload(UIStagedDownload staged)
    {
        ArgumentNullException.ThrowIfNull(staged);

        return new UIClaimedDownload(
            staged.FileName,
            staged.ContentType,
            async (destinationPath, ct) =>
            {
                await using (staged.ConfigureAwait(false))
                {
                    var fullDestination = Path.GetFullPath(destinationPath);
                    var directory = Path.GetDirectoryName(fullDestination);
                    if (!string.IsNullOrEmpty(directory))
                        _ = Directory.CreateDirectory(directory);

                    var tempDirectory = string.IsNullOrEmpty(directory) ? "." : directory;
                    var tempPath = Path.Combine(tempDirectory, $".{Path.GetFileName(fullDestination)}.{Guid.NewGuid():N}.tmp");

                    try
                    {
                        long bytesWritten;
                        FileStream destination = new(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                        await using (destination.ConfigureAwait(false))
                        {
                            if (staged.WriteToAsync is not null)
                            {
                                bytesWritten = await staged.WriteBoundedToAsync(destination, ct).ConfigureAwait(false);
                            }
                            else
                            {
                                await staged.Content.CopyToAsync(destination, ct).ConfigureAwait(false);
                                bytesWritten = destination.Length;
                            }
                        }

                        File.Move(tempPath, fullDestination, overwrite: true);
                        return (true, bytesWritten);
                    }
                    catch
                    {
                        try
                        {
                            if (File.Exists(tempPath))
                                File.Delete(tempPath);
                        }
                        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                        {
                        }

                        throw;
                    }
                }
            },
            staged.DisposeAsync
        );
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _completed, 1) == 0)
            _discardAsync().AsTask().GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => Interlocked.Exchange(ref _completed, 1) == 0 ? _discardAsync() : ValueTask.CompletedTask;
}

/// <summary>
/// Content staged for the client to download, and the stream it is read from.
/// </summary>
public sealed class UIStagedDownload : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// Gets the file name offered to the client.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    /// Gets the content type served.
    /// </summary>
    public required string ContentType { get; init; }

    /// <summary>
    /// Gets the readable content.
    /// </summary>
    public required Stream Content { get; init; }

    /// <summary>
    /// Gets an optional streaming writer used instead of <see cref="Content"/> when the download was staged without buffering to disk.
    /// </summary>
    public Func<Stream, CancellationToken, ValueTask>? WriteToAsync { get; init; }

    /// <summary>
    /// Gets the maximum byte count allowed while streaming <see cref="WriteToAsync"/>, or <see langword="null"/> when unbounded.
    /// </summary>
    public long? MaxBytes { get; init; }

    /// <summary>Streams <see cref="WriteToAsync"/> into <paramref name="destination"/> while enforcing <see cref="MaxBytes"/>, returning the bytes written.</summary>
    public ValueTask<long> WriteBoundedToAsync(Stream destination, CancellationToken cancellationToken = default)
        => WriteBoundedToAsync(WriteToAsync ?? throw new InvalidOperationException("The staged download carries no streaming producer."), MaxBytes, destination, cancellationToken);

    /// <summary>Runs <paramref name="writeAsync"/> against <paramref name="destination"/> while enforcing <paramref name="maxBytes"/>, returning the bytes written.</summary>
    public static async ValueTask<long> WriteBoundedToAsync(Func<Stream, CancellationToken, ValueTask> writeAsync, long? maxBytes, Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(writeAsync);
        ArgumentNullException.ThrowIfNull(destination);

        using BoundedWriteStream bounded = new(destination, maxBytes);
        await writeAsync(bounded, cancellationToken).ConfigureAwait(false);
        return bounded.BytesWritten;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => Content.DisposeAsync();

    /// <inheritdoc />
    public void Dispose()
        => Content.Dispose();

    private sealed class BoundedWriteStream(Stream inner, long? maxBytes) : Stream
    {
        public long BytesWritten { get; private set; }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => BytesWritten;
        public override long Position
        {
            get => BytesWritten;
            set => throw new NotSupportedException();
        }

        public override void Flush()
            => inner.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken)
            => inner.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin)
            => throw new NotSupportedException();

        public override void SetLength(long value)
            => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
            => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            EnsureAllowance(buffer.Length);
            inner.Write(buffer);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            EnsureAllowance(buffer.Length);
            return inner.WriteAsync(buffer, cancellationToken);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        private void EnsureAllowance(int count)
        {
            if (count <= 0)
                return;

            BytesWritten += count;
            if (maxBytes is long limit && BytesWritten > limit)
                throw new InvalidOperationException("Staged download limit exceeded.");
        }
    }
}
