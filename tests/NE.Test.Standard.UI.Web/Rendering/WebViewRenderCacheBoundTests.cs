using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The bound on what the process keeps in memory: the key is a view, a language and a fingerprint, and the language
/// comes from the session, so an application that took it from the request could otherwise grow this without end.
/// </summary>
public sealed class WebViewRenderCacheBoundTests : IDisposable
{
    private readonly TempDirectory _folder = new("ne-render-cache-tests");

    public void Dispose()
        => _folder.Dispose();

    [Fact]
    public async Task TheOldestReadIsDroppedOnceTheBoundIsPassed()
    {
        FileSystemWebViewRenderCache cache = CreateCache(maxHeldRenders: 4);

        for (var i = 0; i < 12; i++)
            await cache.SetRenderAsync(Key(i), Render(i), CancellationToken.None);

        // With the files gone, only what the process still holds can answer.
        Directory.Delete(_folder.Path, recursive: true);

        Assert.Null(await cache.GetRenderAsync(Key(0), CancellationToken.None));
        Assert.NotNull(await cache.GetRenderAsync(Key(11), CancellationToken.None));
    }

    [Fact]
    public async Task AKeyReadAgainOutlivesTheOnesWrittenBesideIt()
    {
        FileSystemWebViewRenderCache cache = CreateCache(maxHeldRenders: 4);

        for (var i = 0; i < 4; i++)
            await cache.SetRenderAsync(Key(i), Render(i), CancellationToken.None);

        // Reading the first one makes it the most recent, so the write that passes the bound drops the two behind it.
        Assert.NotNull(await cache.GetRenderAsync(Key(0), CancellationToken.None));

        await cache.SetRenderAsync(Key(4), Render(4), CancellationToken.None);

        Directory.Delete(_folder.Path, recursive: true);

        Assert.NotNull(await cache.GetRenderAsync(Key(0), CancellationToken.None));
        Assert.NotNull(await cache.GetRenderAsync(Key(4), CancellationToken.None));
        Assert.Null(await cache.GetRenderAsync(Key(1), CancellationToken.None));
        Assert.Null(await cache.GetRenderAsync(Key(2), CancellationToken.None));
    }

    /// <summary>A count alone lets a few large pages hold hundreds of megabytes; the byte bound drops the oldest past it.</summary>
    [Fact]
    public async Task TheOldestReadIsDroppedOnceTheByteBoundIsPassed()
    {
        // Each render holds 18 + 2 bytes of page and 4 of its init binding, 24 bytes; four fit under 100, a fifth passes it and trims back to 75.
        FileSystemWebViewRenderCache cache = CreateCache(maxHeldRenders: 100, maxHeldBytes: 100);

        for (var i = 0; i < 5; i++)
        {
            await cache.SetRenderAsync(Key(i), new WebCachedViewRender { Html = Encoding.UTF8.GetBytes(new string('h', 18)), MetadataJson = "{}"u8.ToArray(), InitBindingIds = [i] }, CancellationToken.None);
        }

        Directory.Delete(_folder.Path, recursive: true);

        Assert.Null(await cache.GetRenderAsync(Key(0), CancellationToken.None));
        Assert.Null(await cache.GetRenderAsync(Key(1), CancellationToken.None));
        Assert.NotNull(await cache.GetRenderAsync(Key(4), CancellationToken.None));
        Assert.True(cache.HeldBytes <= 75);
    }

    [Fact]
    public void ABoundOfNothingIsRefused()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => CreateCache(maxHeldRenders: 0));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => CreateCache(maxHeldRenders: 4, maxHeldBytes: 0));
    }

    [Fact]
    public async Task ASingleOversizedEntryDoesNotStayHeldPastTheByteBound()
    {
        InMemoryWebViewRenderCache cache = new(Options.Create(new WebViewRenderCacheOptions { MaxHeldRenders = 8, MaxHeldBytes = 32 }));

        await cache.SetRenderAsync(Key(0), new WebCachedViewRender { Html = Encoding.UTF8.GetBytes(new string('x', 128)), MetadataJson = "{}"u8.ToArray(), InitBindingIds = [] }, CancellationToken.None);

        Assert.Equal(0, cache.HeldBytes);
        Assert.Null(await cache.GetRenderAsync(Key(0), CancellationToken.None));
    }

    private FileSystemWebViewRenderCache CreateCache(int maxHeldRenders, long maxHeldBytes = 1024 * 1024)
        => new(Options.Create(new WebViewRenderCacheOptions
        {
            DirectoryPath = _folder.Path,
            ClearOnStartup = false,
            MaxHeldRenders = maxHeldRenders,
            MaxHeldBytes = maxHeldBytes
        }));

    private static string Key(int index)
        => string.Create(CultureInfo.InvariantCulture, $"/view:lang-{index}:fingerprint");

    private static WebCachedViewRender Render(int index)
        => new()
        {
            Html = Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"<p>{index}</p>")),
            MetadataJson = "{}"u8.ToArray(),
            InitBindingIds = [index]
        };
}
