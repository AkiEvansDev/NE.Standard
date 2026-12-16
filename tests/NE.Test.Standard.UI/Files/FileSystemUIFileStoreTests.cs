using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Files;
using NE.Standard.UI.Shell.Files;
using Xunit;

namespace NE.Test.Standard.UI.Files;

/// <summary>Covers what the store leaves on disk: metadata lives in memory, so orphaned content is never removed.</summary>
public sealed class FileSystemUIFileStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"ne.test.files.{Guid.NewGuid():N}");

    /// <summary>The orphan sweep deletes what the store does not claim, so each application's default root is its own.</summary>
    [Fact]
    public void DefaultRootIsTheApplicationsOwnUnderTheTempFolder()
    {
        var root = FileSystemUIFileStore.DefaultRoot();
        var entry = Assembly.GetEntryAssembly()?.GetName().Name ?? "application";

        Assert.StartsWith(Path.Combine(Path.GetTempPath(), "ne.standard.ui.files") + Path.DirectorySeparatorChar, root, StringComparison.Ordinal);
        Assert.StartsWith(UIApplicationStorage.ToSegment(entry, "application") + "-", Path.GetFileName(root), StringComparison.Ordinal);
        Assert.Equal(root, FileSystemUIFileStore.DefaultRoot());
    }

    [Fact]
    public void TwoApplicationsGetTwoDefaultRoots()
    {
        var shop = UIApplicationStorage.TempDirectory("ne.standard.ui.files", "Shop", "/srv/shop/");
        var blog = UIApplicationStorage.TempDirectory("ne.standard.ui.files", "Blog", "/srv/blog/");
        var shopCopy = UIApplicationStorage.TempDirectory("ne.standard.ui.files", "Shop", "/srv/shop-staging/");

        Assert.NotEqual(shop, blog);
        Assert.NotEqual(shop, shopCopy);
        Assert.Equal(shop, UIApplicationStorage.TempDirectory("ne.standard.ui.files", "Shop", "/srv/shop/"));
    }

    [Fact]
    public async Task FailedUploadLeavesNothingBehind()
    {
        using FileSystemUIFileStore store = CreateStore();

        _ = await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.SaveUploadAsync("session", "selection", "oversized.txt", "text/plain", new ThrowingStream(), CancellationToken.None)
        );

        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public async Task CleanupRemovesContentNoMetadataClaims()
    {
        using FileSystemUIFileStore store = CreateStore();

        var orphan = Path.Combine(_root, "abandoned.upload");
        DateTime utcNow = DateTime.UtcNow;

        await File.WriteAllTextAsync(orphan, "left behind", CancellationToken.None);
        File.SetLastWriteTimeUtc(orphan, utcNow - TimeSpan.FromHours(2));

        var removed = await store.CleanupAsync(utcNow, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1), CancellationToken.None);

        Assert.Equal(1, removed);
        Assert.False(File.Exists(orphan));
    }

    [Fact]
    public async Task CleanupKeepsContentWithinItsRetention()
    {
        using FileSystemUIFileStore store = CreateStore();

        UIUploadFile file = await store.SaveUploadAsync(
            "session",
            "selection",
            "kept.txt",
            "text/plain",
            new MemoryStream(Encoding.UTF8.GetBytes("kept")),
            CancellationToken.None
        );

        var removed = await store.CleanupAsync(DateTime.UtcNow, TimeSpan.FromHours(1), TimeSpan.FromHours(1), CancellationToken.None);

        Assert.Equal(0, removed);
        _ = Assert.Single(Directory.GetFiles(_root));
        Assert.Equal("kept.txt", file.FileName);
    }

    [Fact]
    public async Task DownloadTokenIsSingleUse()
    {
        using FileSystemUIFileStore store = CreateStore();

        var token = await store.StageDownloadAsync(
            "session",
            "report.txt",
            "text/plain",
            new MemoryStream(Encoding.UTF8.GetBytes("staged")),
            CancellationToken.None
        );

        Assert.Null(await store.TakeDownloadAsync("other-session", token, CancellationToken.None));

        UIStagedDownload? taken = await store.TakeDownloadAsync("session", token, CancellationToken.None);

        Assert.NotNull(taken);
        Assert.Equal("report.txt", taken.FileName);

        using StreamReader reader = new(taken.Content);
        Assert.Equal("staged", await reader.ReadToEndAsync(CancellationToken.None));

        Assert.Null(await store.TakeDownloadAsync("session", token, CancellationToken.None));
    }

    /// <summary>The upload endpoint asks for a session's bytes on every request; the running count must follow every way a file leaves.</summary>
    [Fact]
    public async Task UploadedBytesFollowEachSessionThroughEveryRemoval()
    {
        using FileSystemUIFileStore store = CreateStore();
        var entry = UIAllowanceCharge.Overhead("file.txt");

        _ = await SaveAsync(store, "session-1", "selection-1", "four");
        _ = await SaveAsync(store, "session-1", "selection-2", "sixsix");
        _ = await SaveAsync(store, "session-2", "selection-3", "xyz");

        Assert.Equal(10 + (2 * entry), await store.GetUploadedBytesAsync("session-1", CancellationToken.None));
        Assert.Equal(3 + entry, await store.GetUploadedBytesAsync("session-2", CancellationToken.None));
        Assert.Equal(13 + (3 * entry), await store.GetTotalUploadedBytesAsync(CancellationToken.None));

        await store.RemoveSelectionAsync("session-1", "selection-1", CancellationToken.None);

        Assert.Equal(6 + entry, await store.GetUploadedBytesAsync("session-1", CancellationToken.None));
        Assert.Equal(9 + (2 * entry), await store.GetTotalUploadedBytesAsync(CancellationToken.None));

        await store.MoveSessionAsync("session-1", "session-1", CancellationToken.None);
        Assert.Equal(6 + entry, await store.GetUploadedBytesAsync("session-1", CancellationToken.None));
        Assert.Equal(9 + (2 * entry), await store.GetTotalUploadedBytesAsync(CancellationToken.None));

        await store.MoveSessionAsync("session-1", "session-3", CancellationToken.None);

        Assert.Equal(0, await store.GetUploadedBytesAsync("session-1", CancellationToken.None));
        Assert.Equal(6 + entry, await store.GetUploadedBytesAsync("session-3", CancellationToken.None));
        Assert.Equal(9 + (2 * entry), await store.GetTotalUploadedBytesAsync(CancellationToken.None));

        await store.RemoveSessionAsync("session-3", CancellationToken.None);
        _ = await store.CleanupAsync(DateTime.UtcNow + TimeSpan.FromHours(2), TimeSpan.FromHours(1), TimeSpan.FromHours(1), CancellationToken.None);

        Assert.Equal(0, await store.GetUploadedBytesAsync("session-3", CancellationToken.None));
        Assert.Equal(0, await store.GetUploadedBytesAsync("session-2", CancellationToken.None));
        Assert.Equal(0, await store.GetTotalUploadedBytesAsync(CancellationToken.None));
    }

    /// <summary>A session's uploads are found by its own entry: one session's selection and removal leave another's alone.</summary>
    [Fact]
    public async Task ASessionsSelectionAndRemovalReachOnlyItsOwnUploads()
    {
        using FileSystemUIFileStore store = CreateStore();

        UIUploadFile mine = await SaveAsync(store, "session-1", "selection", "mine");
        UIUploadFile theirs = await SaveAsync(store, "session-2", "selection", "theirs");

        Assert.Equal([mine.FileId], [.. (await store.GetSelectionAsync("session-1", "selection", CancellationToken.None)).Select(static file => file.FileId)]);
        Assert.Null(await store.GetUploadAsync("session-1", theirs.FileId, CancellationToken.None));

        await store.RemoveSessionAsync("session-1", CancellationToken.None);

        Assert.Empty(await store.GetSelectionAsync("session-1", "selection", CancellationToken.None));
        _ = Assert.Single(await store.GetSelectionAsync("session-2", "selection", CancellationToken.None));
        Assert.Equal(1, store.Count);
        Assert.Equal(6, store.Size);
    }

    [Fact]
    public async Task DownloadStagingEnforcesPerSessionAndTotalQuotas()
    {
        ServiceCollection services = new();
        UIApplicationBuilder builder = new();
        var entry = UIAllowanceCharge.Overhead("a.txt");

        _ = builder.ConfigureFiles(options =>
        {
            options.StorageRoot = _root;
            options.MaxDownloadBytesPerSession = entry + 10;
            options.MaxDownloadBytesTotal = (2 * entry) + 14;
        });

        using FileSystemUIFileStore store = new(builder.Build(services.BuildServiceProvider(validateScopes: true)));

        var firstToken = await store.StageDownloadAsync("session-1", "a.txt", "text/plain", new MemoryStream(Encoding.UTF8.GetBytes("123456")), CancellationToken.None);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.StageDownloadAsync("session-1", "b.txt", "text/plain", new MemoryStream(Encoding.UTF8.GetBytes("123456")), CancellationToken.None)
        );

        _ = await store.StageDownloadAsync("session-2", "c.txt", "text/plain", new MemoryStream(Encoding.UTF8.GetBytes("123456")), CancellationToken.None);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.StageDownloadAsync("session-3", "d.txt", "text/plain", new MemoryStream(Encoding.UTF8.GetBytes("1234")), CancellationToken.None)
        );

        UIStagedDownload? taken = await store.TakeDownloadAsync("session-1", firstToken, CancellationToken.None);
        Assert.NotNull(taken);
        await taken.Content.DisposeAsync();

        _ = await store.StageDownloadAsync("session-1", "e.txt", "text/plain", new MemoryStream(Encoding.UTF8.GetBytes("123456")), CancellationToken.None);
    }

    [Fact]
    public async Task ZeroByteDownloadsStillCountAgainstSessionQuota()
    {
        ServiceCollection services = new();
        UIApplicationBuilder builder = new();
        var entry = UIAllowanceCharge.Overhead("empty.txt");

        _ = builder.ConfigureFiles(options =>
        {
            options.StorageRoot = _root;
            options.MaxDownloadBytesPerSession = 2 * entry;
            options.MaxDownloadBytesTotal = 4 * entry;
        });

        using FileSystemUIFileStore store = new(builder.Build(services.BuildServiceProvider(validateScopes: true)));

        var first = await store.StageDownloadAsync("session-1", "empty.txt", "text/plain", Stream.Null, CancellationToken.None);
        _ = await store.StageDownloadAsync("session-1", "empty.txt", "text/plain", Stream.Null, CancellationToken.None);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.StageDownloadAsync("session-1", "empty.txt", "text/plain", Stream.Null, CancellationToken.None)
        );

        Assert.Equal(2, store.Count);
        Assert.Equal(0, store.Size);

        UIStagedDownload? taken = await store.TakeDownloadAsync("session-1", first, CancellationToken.None);
        Assert.NotNull(taken);
        await taken.Content.DisposeAsync();

        _ = await store.StageDownloadAsync("session-1", "empty.txt", "text/plain", Stream.Null, CancellationToken.None);
    }

    [Fact]
    public async Task LocalUploadRegistrationReadsOriginalFileWithoutCopyingOrDeletingIt()
    {
        var externalDir = Path.Combine(Path.GetTempPath(), $"ne-external-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(externalDir);
        var externalFile = Path.Combine(externalDir, "dataset.bin");
        var payload = Encoding.UTF8.GetBytes("zero-copy local payload");
        await File.WriteAllBytesAsync(externalFile, payload, TestContext.Current.CancellationToken);

        try
        {
            using (FileSystemUIFileStore store = CreateStore())
            {
                UIUploadFile registered = await store.RegisterLocalUploadAsync("session-1", "sel-1", externalFile, contentType: "application/octet-stream", cancellationToken: TestContext.Current.CancellationToken);

                Assert.Equal("dataset.bin", registered.FileName);
                Assert.Equal(payload.Length, registered.Size);
                Assert.Equal(0, store.Size);

                Stream? opened = await store.OpenUploadAsync("session-1", registered.FileId, TestContext.Current.CancellationToken);
                Assert.NotNull(opened);
                await using (opened)
                {
                    using MemoryStream readBack = new();
                    await opened.CopyToAsync(readBack, TestContext.Current.CancellationToken);
                    Assert.Equal(payload, readBack.ToArray());
                }

                await store.RemoveSelectionAsync("session-1", "sel-1", TestContext.Current.CancellationToken);
                Assert.True(File.Exists(externalFile));
            }

            Assert.True(File.Exists(externalFile));
        }
        finally
        {
            if (Directory.Exists(externalDir))
                Directory.Delete(externalDir, recursive: true);
        }
    }

    [Fact]
    public async Task StreamingAndStagedDownloadsDeliverDirectlyToDestinationFile()
    {
        var targetDir = Path.Combine(_root, "delivered");
        using FileSystemUIFileStore store = CreateStore();

        var streamToken = await store.StageDownloadAsync(
            "session-1",
            "report.csv",
            "text/csv",
            static (output, ct) => output.WriteAsync(Encoding.UTF8.GetBytes("id,name\r\n1,Alpha\r\n"), ct),
            TestContext.Current.CancellationToken
        );

        var streamDest = Path.Combine(targetDir, "report.csv");
        Assert.True(await store.TryDeliverDownloadAsync("session-1", streamToken, streamDest, TestContext.Current.CancellationToken));
        Assert.False(await store.TryDeliverDownloadAsync("session-1", streamToken, streamDest, TestContext.Current.CancellationToken));
        Assert.Equal("id,name\r\n1,Alpha\r\n", await File.ReadAllTextAsync(streamDest, TestContext.Current.CancellationToken));

        var stagedToken = await store.StageDownloadAsync("session-1", "notes.txt", "text/plain", new MemoryStream(Encoding.UTF8.GetBytes("moved-directly")), TestContext.Current.CancellationToken);
        var stagedDest = Path.Combine(targetDir, "notes.txt");
        Assert.True(await store.TryDeliverDownloadAsync("session-1", stagedToken, stagedDest, TestContext.Current.CancellationToken));
        Assert.Equal("moved-directly", await File.ReadAllTextAsync(stagedDest, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StreamingDownloadsEnforceDynamicQuotasConcurrentlyAndReleaseFreedHeadroom()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var entry = UIAllowanceCharge.Overhead("a.csv");
        ServiceCollection services = new();
        UIApplicationBuilder builder = new();

        _ = builder.ConfigureFiles(options =>
        {
            options.StorageRoot = _root;
            options.MaxDownloadBytesPerSession = (2 * entry) + 12;
            options.MaxDownloadBytesTotal = (2 * entry) + 12;
        });

        using FileSystemUIFileStore store = new(builder.Build(services.BuildServiceProvider(validateScopes: true)));

        // Stage a buffered 10-byte download first, then stage a streaming download while only 2 bytes of room remain.
        var bufferedToken = await store.StageDownloadAsync("s-1", "a.csv", "text/csv", new MemoryStream(new byte[10]), ct);
        var sequentialStreamToken = await store.StageDownloadAsync("s-1", "b.csv", "text/csv", static (output, token) => output.WriteAsync(new byte[10], token), ct);

        // Once the buffered download is consumed, the streaming download sees the freed 10 bytes dynamically instead of a stale 2-byte snapshot.
        UIStagedDownload? takenBuffered = await store.TakeDownloadAsync("s-1", bufferedToken, ct);
        Assert.NotNull(takenBuffered);
        await takenBuffered.DisposeAsync();

        var sequentialDest = Path.Combine(_root, "out", "sequential.csv");
        Assert.True(await store.TryDeliverDownloadAsync("s-1", sequentialStreamToken, sequentialDest, ct));
        Assert.Equal(10, new FileInfo(sequentialDest).Length);

        // Two concurrent streaming downloads share live quota: the second chunk crossing the shared 12-byte ceiling fails immediately and releases cleanly.
        TaskCompletionSource firstWroteChunk = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);

        var concurrentOne = await store.StageDownloadAsync("s-1", "a.csv", "text/csv", async (output, token) =>
        {
            await output.WriteAsync(new byte[8], token).ConfigureAwait(false);
            firstWroteChunk.SetResult();
            await releaseFirst.Task.WaitAsync(token).ConfigureAwait(false);
        }, ct);

        var concurrentTwo = await store.StageDownloadAsync("s-2", "b.csv", "text/csv", static (output, token) => output.WriteAsync(new byte[8], token), ct);

        Task<bool> firstDelivery = store.TryDeliverDownloadAsync("s-1", concurrentOne, Path.Combine(_root, "out", "c1.csv"), ct);
        await firstWroteChunk.Task.WaitAsync(ct);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.TryDeliverDownloadAsync("s-2", concurrentTwo, Path.Combine(_root, "out", "c2.csv"), ct)
        );

        releaseFirst.SetResult();
        Assert.True(await firstDelivery.ConfigureAwait(true));

        // All quota was released, so a fresh 12-byte download now succeeds.
        var freshToken = await store.StageDownloadAsync("s-1", "a.csv", "text/csv", static (output, token) => output.WriteAsync(new byte[12], token), ct);
        Assert.True(await store.TryDeliverDownloadAsync("s-1", freshToken, Path.Combine(_root, "out", "fresh.csv"), ct));
    }

    [Fact]
    public async Task FailedTryDeliverDownloadPreservesPreExistingDestinationFile()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var dest = Path.Combine(_root, "existing", "report.csv");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        await File.WriteAllTextAsync(dest, "original-keep", ct);

        using FileSystemUIFileStore store = CreateStore();
        var failingToken = await store.StageDownloadAsync("s-1", "report.csv", "text/csv", static async (output, token) =>
        {
            await output.WriteAsync(Encoding.UTF8.GetBytes("partial"), token).ConfigureAwait(false);
            throw new InvalidOperationException("Producer failed mid-stream.");
        }, ct);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => store.TryDeliverDownloadAsync("s-1", failingToken, dest, ct));
        Assert.Equal("original-keep", await File.ReadAllTextAsync(dest, ct));
        _ = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(dest)!));
    }

    [Fact]
    public async Task LocalUploadAllowsConcurrentDeleteCapsGrowthAtMaxFileSizeAndReturnsNullWhenGone()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var externalDir = Path.Combine(Path.GetTempPath(), $"ne-local-cap-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(externalDir);
        var externalFile = Path.Combine(externalDir, "growing.bin");
        await File.WriteAllBytesAsync(externalFile, [1, 2, 3, 4], ct);

        try
        {
            ServiceCollection services = new();
            UIApplicationBuilder builder = new();
            _ = builder.ConfigureFiles(options =>
            {
                options.StorageRoot = _root;
                options.MaxFileSize = 6;
            });

            using FileSystemUIFileStore store = new(builder.Build(services.BuildServiceProvider(validateScopes: true)));
            UIUploadFile registered = await store.RegisterLocalUploadAsync("s-1", "sel-1", externalFile, cancellationToken: ct);

            // Grow the external file past MaxFileSize (6 bytes -> 10 bytes); OpenUploadAsync caps reads at 6 bytes.
            await File.WriteAllBytesAsync(externalFile, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10], ct);

            Stream? capped = await store.OpenUploadAsync("s-1", registered.FileId, ct);
            Assert.NotNull(capped);
            await using (capped)
            {
                using MemoryStream copy = new();
                await capped.CopyToAsync(copy, ct);
                Assert.Equal([1, 2, 3, 4, 5, 6], copy.ToArray());

                // FileShare.Delete lets the user delete the local file even while an upload stream is open.
                File.Delete(externalFile);
            }

            // Once the local file is gone, OpenUploadAsync returns null instead of throwing FileNotFoundException.
            Assert.Null(await store.OpenUploadAsync("s-1", registered.FileId, ct));
        }
        finally
        {
            if (Directory.Exists(externalDir))
                Directory.Delete(externalDir, recursive: true);
        }
    }

    private static Task<UIUploadFile> SaveAsync(FileSystemUIFileStore store, string sessionId, string selectionId, string content)
        => store.SaveUploadAsync(sessionId, selectionId, "file.txt", "text/plain", new MemoryStream(Encoding.UTF8.GetBytes(content)), CancellationToken.None);

    private FileSystemUIFileStore CreateStore()
    {
        ServiceCollection services = new();
        UIApplicationBuilder builder = new();

        _ = builder.ConfigureFiles(options => options.StorageRoot = _root);

        return new FileSystemUIFileStore(builder.Build(services.BuildServiceProvider(validateScopes: true)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    /// <summary>Stands for <c>LimitedStream</c> refusing an oversized part mid-copy.</summary>
    private sealed class ThrowingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => 0;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
            => throw new InvalidOperationException("The file exceeds the limit.");

        public override void Flush()
            => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin)
            => throw new NotSupportedException();

        public override void SetLength(long value)
            => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();
    }
}
