using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Shell.Files;

namespace NE.Standard.UI.Files;

internal sealed partial class FileSystemUIFileStore
{
    /// <inheritdoc />
    public async Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentNullException.ThrowIfNull(content);

        DateTime now = DateTime.UtcNow;
        var overhead = UIAllowanceCharge.Overhead(fileName);
        List<string>? sweptPaths;
        long allowedBytes;

        lock (_downloadsSync)
        {
            (_, sweptPaths) = SweepExpiredDownloadsNoLock(now, _options.DownloadRetention);
            allowedBytes = GetRemainingDownloadAllowanceNoLock(sessionId) - overhead;
        }

        DeleteAll(sweptPaths);

        if (allowedBytes < 0)
            throw new InvalidOperationException("Staged download limit exceeded.");

        var token = CreateId();
        var path = Path.Combine(_root, $"{token}.download");
        var size = await CopyToBoundedFileAsync(content, path, allowedBytes, cancellationToken).ConfigureAwait(false);
        var charged = overhead + size;
        var rejected = false;

        lock (_downloadsSync)
        {
            (_, sweptPaths) = SweepExpiredDownloadsNoLock(DateTime.UtcNow, _options.DownloadRetention);

            if (!TryReserveDownloadBytesNoLock(sessionId, charged))
            {
                rejected = true;
            }
            else
            {
                _downloads[(sessionId, token)] = new StoredDownload(fileName, contentType, path, Producer: null, Lease: null, size, charged, DateTime.UtcNow);
                _downloadCount++;
                _downloadSize += size;
            }
        }

        DeleteAll(sweptPaths);

        if (rejected)
        {
            Delete(path);
            throw new InvalidOperationException("Staged download limit exceeded.");
        }

        return token;
    }

    private (int RemovedCount, List<string>? Paths) SweepExpiredDownloadsNoLock(DateTime utcNow, TimeSpan downloadRetention)
    {
        List<(string SessionId, string Token)>? expiredKeys = null;
        List<string>? paths = null;

        foreach (KeyValuePair<(string SessionId, string Token), StoredDownload> entry in _downloads)
        {
            if (entry.Value.CreatedAtUtc + downloadRetention <= utcNow)
                (expiredKeys ??= []).Add(entry.Key);
        }

        if (expiredKeys is null)
            return (0, null);

        for (var i = 0; i < expiredKeys.Count; i++)
        {
            (var sessionId, var token) = expiredKeys[i];
            if (!_downloads.Remove((sessionId, token), out StoredDownload? removed))
                continue;

            _downloadCount--;
            _downloadSize -= removed.Size;

            if (removed.Lease is not null)
                ReleaseLeaseNoLock(removed.Lease);
            else
                ReleaseDownloadBytesNoLock(sessionId, removed.Charged);

            if (removed.Path is { } path)
                (paths ??= []).Add(path);
        }

        return (expiredKeys.Count, paths);
    }

    private void ReleaseLeaseNoLock(DownloadLease lease)
    {
        if (lease.Released)
            return;

        lease.Released = true;
        _ = _activeLeases.Remove(lease);
        ReleaseDownloadBytesNoLock(lease.SessionId, lease.ReservedBytes);
        lease.ReservedBytes = 0;
    }

    private void ReleaseDownloadBytesNoLock(string sessionId, long bytes)
    {
        if (bytes <= 0)
            return;

        _totalDownloadBytes = Math.Max(0, _totalDownloadBytes - bytes);

        if (!_sessionDownloadBytes.TryGetValue(sessionId, out var current))
            return;

        var updated = current - bytes;
        if (updated <= 0)
            _ = _sessionDownloadBytes.Remove(sessionId);
        else
            _sessionDownloadBytes[sessionId] = updated;
    }

    private long GetRemainingDownloadAllowanceNoLock(string sessionId)
    {
        var sessionBytes = _sessionDownloadBytes.TryGetValue(sessionId, out var held) ? held : 0;
        var sessionRemaining = _options.MaxDownloadBytesPerSession - sessionBytes;

        if (_options.MaxDownloadBytesTotal is > 0 and var maxTotal)
            return Math.Min(sessionRemaining, maxTotal - _totalDownloadBytes);

        return sessionRemaining;
    }

    private bool TryReserveDownloadBytesNoLock(string sessionId, long addedBytes)
    {
        if (addedBytes < 0 || GetRemainingDownloadAllowanceNoLock(sessionId) < addedBytes)
            return false;

        if (addedBytes == 0)
            return true;

        _sessionDownloadBytes[sessionId] = (_sessionDownloadBytes.TryGetValue(sessionId, out var current) ? current : 0) + addedBytes;
        _totalDownloadBytes += addedBytes;
        return true;
    }

    private static void DeleteAll(List<string>? paths)
    {
        if (paths is null)
            return;

        for (var i = 0; i < paths.Count; i++)
            Delete(paths[i]);
    }

    private static async Task<long> CopyToBoundedFileAsync(Stream content, string path, long maxBytes, CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(FileBufferSize);
        long total = 0;

        try
        {
            FileStream destination = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, FileBufferSize, AsyncSequentialOptions);

            await using (destination.ConfigureAwait(false))
            {
                int read;

                while ((read = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += read;

                    if (total > maxBytes)
                        throw new InvalidOperationException("Staged download limit exceeded.");

                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }

                return total;
            }
        }
        catch
        {
            Delete(path);
            throw;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <inheritdoc />
    public Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Func<Stream, CancellationToken, ValueTask> writeAsync, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentNullException.ThrowIfNull(writeAsync);

        cancellationToken.ThrowIfCancellationRequested();

        var overhead = UIAllowanceCharge.Overhead(fileName);
        var token = CreateId();
        List<string>? sweptPaths;
        var rejected = false;

        lock (_downloadsSync)
        {
            DateTime now = DateTime.UtcNow;
            (_, sweptPaths) = SweepExpiredDownloadsNoLock(now, _options.DownloadRetention);

            if (!TryReserveDownloadBytesNoLock(sessionId, overhead))
            {
                rejected = true;
            }
            else
            {
                DownloadLease lease = new(this, sessionId, overhead);
                _ = _activeLeases.Add(lease);
                _downloads[(sessionId, token)] = new StoredDownload(fileName, contentType, Path: null, Producer: writeAsync, Lease: lease, Size: 0, Charged: overhead, now);
                _downloadCount++;
            }
        }

        DeleteAll(sweptPaths);

        return rejected
            ? throw new InvalidOperationException("Staged download limit exceeded.")
            : Task.FromResult(token);
    }

    /// <inheritdoc />
    public Task<UIStagedDownload?> TakeDownloadAsync(string sessionId, string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        cancellationToken.ThrowIfCancellationRequested();

        StoredDownload? stored;

        // Removed on read, so the same URL cannot be fetched twice.
        lock (_downloadsSync)
        {
            if (!_downloads.Remove((sessionId, token), out stored))
                return Task.FromResult<UIStagedDownload?>(null);

            _downloadCount--;

            if (stored.Producer is null)
            {
                _downloadSize -= stored.Size;
                ReleaseDownloadBytesNoLock(sessionId, stored.Charged);
            }
        }

        if (stored.Producer is not null)
        {
            DownloadLease lease = stored.Lease!;

            return Task.FromResult<UIStagedDownload?>(new UIStagedDownload
            {
                FileName = stored.FileName,
                ContentType = stored.ContentType,
                Content = new LeaseReleaseStream(lease),
                WriteToAsync = (destination, ct) => RunLeasedProducerAsync(stored.Producer, lease, destination, ct),
                MaxBytes = null
            });
        }

        // Opened rather than checked first, as an upload is: once its entry is gone the orphan sweep may delete the file meanwhile.
        try
        {
            return Task.FromResult<UIStagedDownload?>(new UIStagedDownload
            {
                FileName = stored.FileName,
                ContentType = stored.ContentType,
                Content = new FileStream(stored.Path!, FileMode.Open, FileAccess.Read, FileShare.Read, FileBufferSize, AsyncSequentialOptions | FileOptions.DeleteOnClose)
            });
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Task.FromResult<UIStagedDownload?>(null);
        }
    }

    private static async ValueTask RunLeasedProducerAsync(Func<Stream, CancellationToken, ValueTask> producer, DownloadLease lease, Stream destination, CancellationToken cancellationToken)
    {
        try
        {
            using LeaseWriteStream bounded = new(destination, lease);
            await producer(bounded, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lease.Release();
        }
    }

    /// <inheritdoc />
    public Task<UIClaimedDownload?> ClaimDownloadAsync(string sessionId, string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        cancellationToken.ThrowIfCancellationRequested();

        StoredDownload? stored;
        string? claimedFullPath = null;

        lock (_downloadsSync)
        {
            if (!_downloads.Remove((sessionId, token), out stored))
                return Task.FromResult<UIClaimedDownload?>(null);

            _downloadCount--;

            if (stored.Producer is null)
            {
                _downloadSize -= stored.Size;
                ReleaseDownloadBytesNoLock(sessionId, stored.Charged);

                if (stored.Path is { } rawPath)
                {
                    claimedFullPath = Path.GetFullPath(rawPath);
                    _ = _claimedDownloadPaths.Add(claimedFullPath);
                }
            }
        }

        if (stored.Producer is null && (claimedFullPath is null || !File.Exists(claimedFullPath)))
        {
            if (claimedFullPath is not null)
                UnclaimDownloadPath(claimedFullPath);

            return Task.FromResult<UIClaimedDownload?>(null);
        }

        UIClaimedDownload claimed = new(
            stored.FileName,
            stored.ContentType,
            async (destinationPath, ct) =>
            {
                try
                {
                    return await DeliverClaimedDownloadAsync(stored, destinationPath, ct).ConfigureAwait(false);
                }
                finally
                {
                    if (claimedFullPath is not null)
                        UnclaimDownloadPath(claimedFullPath);
                }
            },
            () =>
            {
                if (stored.Producer is not null)
                {
                    stored.Lease?.Release();
                }
                else if (claimedFullPath is not null)
                {
                    UnclaimDownloadPath(claimedFullPath);
                    Delete(claimedFullPath);
                }

                return ValueTask.CompletedTask;
            }
        );

        return Task.FromResult<UIClaimedDownload?>(claimed);
    }

    private void UnclaimDownloadPath(string fullPath)
    {
        lock (_downloadsSync)
            _ = _claimedDownloadPaths.Remove(fullPath);
    }

    /// <inheritdoc />
    public async Task<bool> TryDeliverDownloadAsync(string sessionId, string token, string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        UIClaimedDownload? claimed = await ClaimDownloadAsync(sessionId, token, cancellationToken).ConfigureAwait(false);
        if (claimed is null)
            return false;

        await using (claimed.ConfigureAwait(false))
            return (await claimed.DeliverToAsync(destinationPath, cancellationToken).ConfigureAwait(false)).Delivered;
    }

    private static async Task<(bool Delivered, long BytesWritten)> DeliverClaimedDownloadAsync(StoredDownload stored, string destinationPath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var fullDestination = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(fullDestination);
        if (!string.IsNullOrEmpty(directory))
            _ = Directory.CreateDirectory(directory);

        if (stored.Producer is not null)
        {
            var producedBytes = await WriteProducerAtomicallyAsync(stored.Producer, stored.Lease!, fullDestination, cancellationToken).ConfigureAwait(false);
            return (true, producedBytes);
        }

        if (stored.Path is null)
            return (false, 0);

        var fullSource = Path.GetFullPath(stored.Path);
        if (string.Equals(fullSource, fullDestination, StringComparison.OrdinalIgnoreCase))
            return File.Exists(fullSource) ? (true, stored.Size) : (false, 0);

        try
        {
            File.Move(fullSource, fullDestination, overwrite: true);
            return (true, stored.Size);
        }
        catch (FileNotFoundException)
        {
            return (false, 0);
        }
        catch (DirectoryNotFoundException)
        {
            return (false, 0);
        }
        catch (UnauthorizedAccessException)
        {
            Delete(fullSource);
            throw;
        }
        catch (IOException exception) when (!IsCrossVolumeMove(exception, fullDestination))
        {
            // Same-volume move failed (e.g. destination locked by another process or is a directory): clean up staged source without touching destination.
            Delete(fullSource);
            throw;
        }
        catch (IOException)
        {
            var copied = await CopyCrossVolumeAtomicallyAsync(fullSource, fullDestination, cancellationToken).ConfigureAwait(false);
            return copied ? (true, stored.Size) : (false, 0);
        }
    }

    private static async Task<long> WriteProducerAtomicallyAsync(Func<Stream, CancellationToken, ValueTask> producer, DownloadLease lease, string fullDestination, CancellationToken cancellationToken)
    {
        var tempPath = CreateSiblingTempPath(fullDestination);

        try
        {
            long written;
            FileStream destination = new(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, FileBufferSize, AsyncSequentialOptions);
            await using (destination.ConfigureAwait(false))
            {
                using LeaseWriteStream bounded = new(destination, lease);
                await producer(bounded, cancellationToken).ConfigureAwait(false);
                written = bounded.Length;
            }

            File.Move(tempPath, fullDestination, overwrite: true);
            return written;
        }
        catch
        {
            Delete(tempPath);
            throw;
        }
        finally
        {
            lease.Release();
        }
    }

    private static string CreateSiblingTempPath(string fullDestination)
    {
        var directory = Path.GetDirectoryName(fullDestination);
        var targetDir = string.IsNullOrEmpty(directory) ? "." : directory;
        return Path.Combine(targetDir, $".{Path.GetFileName(fullDestination)}.{Guid.NewGuid():N}.tmp");
    }

    private static bool IsCrossVolumeMove(IOException exception, string destinationPath)
        => OperatingSystem.IsWindows()
            ? (exception.HResult & 0xFFFF) == 0x11
            : !Directory.Exists(destinationPath);

    private static async Task<bool> CopyCrossVolumeAtomicallyAsync(string fullSource, string fullDestination, CancellationToken cancellationToken)
    {
        var tempPath = CreateSiblingTempPath(fullDestination);

        try
        {
            FileStream source = new(fullSource, FileMode.Open, FileAccess.Read, FileShare.Read, FileBufferSize, AsyncSequentialOptions);
            await using (source.ConfigureAwait(false))
            {
                FileStream destination = new(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, FileBufferSize, AsyncSequentialOptions);
                await using (destination.ConfigureAwait(false))
                    await source.CopyToAsync(destination, FileBufferSize, cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempPath, fullDestination, overwrite: true);
            return true;
        }
        catch
        {
            Delete(tempPath);
            throw;
        }
        finally
        {
            Delete(fullSource);
        }
    }

    private sealed record StoredDownload(string FileName, string ContentType, string? Path, Func<Stream, CancellationToken, ValueTask>? Producer, DownloadLease? Lease, long Size, long Charged, DateTime CreatedAtUtc);

    private sealed class DownloadLease(FileSystemUIFileStore owner, string sessionId, long initialBytes)
    {
        public string SessionId { get; set; } = sessionId;

        public long ReservedBytes { get; set; } = initialBytes;

        public bool Released { get; set; }

        public void ReserveChunk(int count)
        {
            if (count <= 0)
                return;

            lock (owner._downloadsSync)
            {
                if (Released)
                    throw new InvalidOperationException("Staged download lease has already ended.");

                if (!owner.TryReserveDownloadBytesNoLock(SessionId, count))
                    throw new InvalidOperationException("Staged download limit exceeded.");

                ReservedBytes += count;
            }
        }

        public void Release()
        {
            lock (owner._downloadsSync)
                owner.ReleaseLeaseNoLock(this);
        }
    }

    private sealed class LeaseWriteStream(Stream inner, DownloadLease lease) : Stream
    {
        private long _written;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _written;
        public override long Position
        {
            get => _written;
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
            lease.ReserveChunk(buffer.Length);
            _written += buffer.Length;
            inner.Write(buffer);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            lease.ReserveChunk(buffer.Length);
            _written += buffer.Length;
            return inner.WriteAsync(buffer, cancellationToken);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    private sealed class LeaseReleaseStream(DownloadLease lease) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => 0;
        public override long Position
        {
            get => 0;
            set => ArgumentOutOfRangeException.ThrowIfNotEqual(value, 0L);
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
            => 0;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(0);

        public override long Seek(long offset, SeekOrigin origin)
        {
            ArgumentOutOfRangeException.ThrowIfNotEqual(offset, 0L);
            return 0;
        }

        public override void SetLength(long value)
            => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            lease.Release();
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync()
        {
            lease.Release();
            return base.DisposeAsync();
        }
    }
}
