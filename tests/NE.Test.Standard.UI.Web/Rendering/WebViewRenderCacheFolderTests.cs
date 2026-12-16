using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// What the render cache does with its folder: an entry read whole or not at all, a clear that touches only the cache's own
/// folder, and a start that sweeps what a kept folder gathers.
/// </summary>
public sealed class WebViewRenderCacheFolderTests : IDisposable
{
    private const string Key = "/view:en:fingerprint";

    private readonly TempDirectory _folder = new("ne-render-cache-tests");

    public void Dispose()
        => _folder.Dispose();

    /// <summary>
    /// An entry whose init bindings never reached the disk is a miss: read as "none", a page with a controller would get no values.
    /// </summary>
    [Fact]
    public async Task AnEntryMissingItsInitBindingsIsAMiss()
    {
        await CreateCache().SetRenderAsync(Key, Render(), CancellationToken.None);

        File.Delete(Directory.EnumerateFiles(_folder.Path, "init-bindings.json", SearchOption.AllDirectories).Single());

        FileSystemWebViewRenderCache next = CreateCache();

        Assert.Null(await next.GetRenderAsync(Key, CancellationToken.None));
        Assert.Null(await next.GetInitBindingIdsAsync(Key, CancellationToken.None));
    }

    /// <summary>An entry kept without its page, as a view with a controller keeps it, is its init bindings alone on the disk too.</summary>
    [Fact]
    public async Task AnEntryWithoutItsPageIsItsInitBindingsAlone()
    {
        await CreateCache().SetRenderAsync(Key, new WebCachedViewRender { InitBindingIds = [7] }, CancellationToken.None);

        Assert.Empty(Directory.EnumerateFiles(_folder.Path, "view.html", SearchOption.AllDirectories));

        WebCachedViewRender? read = await CreateCache().GetRenderAsync(Key, CancellationToken.None);

        Assert.NotNull(read);
        Assert.False(read.HasPage);
        Assert.Equal([7], read.InitBindingIds);
    }

    /// <summary>A page written as text by an earlier version, byte order mark first, is served without the mark.</summary>
    [Fact]
    public async Task APageWrittenAsTextIsReadWithoutItsByteOrderMark()
    {
        await CreateCache().SetRenderAsync(Key, Render(), CancellationToken.None);

        var path = Directory.EnumerateFiles(_folder.Path, "view.html", SearchOption.AllDirectories).Single();

        await File.WriteAllTextAsync(path, "<p>cached</p>", Encoding.UTF8, TestContext.Current.CancellationToken);

        WebCachedViewRender? read = await CreateCache().GetRenderAsync(Key, CancellationToken.None);

        Assert.NotNull(read);
        Assert.Equal("<p>cached</p>"u8.ToArray(), read.Html.ToArray());
    }

    /// <summary>The request that caused a render may be gone before it is written; the entry is written whole all the same.</summary>
    [Fact]
    public async Task ACancelledRequestStillWritesTheWholeEntry()
    {
        using CancellationTokenSource cancelled = new();

        await cancelled.CancelAsync();
        await CreateCache().SetRenderAsync(Key, Render(), cancelled.Token);

        WebCachedViewRender? read = await CreateCache().GetRenderAsync(Key, CancellationToken.None);

        Assert.NotNull(read);
        Assert.Equal([7], read.InitBindingIds);
    }

    [Fact]
    public async Task AClearEmptiesOnlyTheCachesOwnFolder()
    {
        _ = Directory.CreateDirectory(_folder.Path);

        var kept = Path.Combine(_folder.Path, "application-file.txt");

        await File.WriteAllTextAsync(kept, "not the cache's", TestContext.Current.CancellationToken);

        FileSystemWebViewRenderCache cache = CreateCache();

        await cache.SetRenderAsync(Key, Render(), CancellationToken.None);
        await cache.ClearAsync(CancellationToken.None);

        Assert.True(File.Exists(kept));
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(_folder.Path, FileSystemWebViewRenderCache.OwnFolderName), "*", SearchOption.AllDirectories));
    }

    /// <summary>A start with a kept folder drops each view's older compiles and the temporary files a stopped writer left.</summary>
    [Fact]
    public async Task ASweepKeepsOnlyEachViewsNewestCompile()
    {
        FileSystemWebViewRenderCache writer = CreateCache();

        await writer.SetRenderAsync("/view:en:old", Render(), CancellationToken.None);
        await writer.SetRenderAsync("/view:en:new", Render(), CancellationToken.None);
        await writer.SetRenderAsync("/other:en:only", Render(), CancellationToken.None);

        var views = Path.Combine(_folder.Path, FileSystemWebViewRenderCache.OwnFolderName);
        DirectoryInfo old = new DirectoryInfo(views).EnumerateDirectories("old-*", SearchOption.AllDirectories).Single();

        old.LastWriteTimeUtc = DateTime.UtcNow.AddDays(-1);

        var abandoned = Path.Combine(views, ".view.html.abandoned.tmp");
        var fresh = Path.Combine(views, ".view.html.writing.tmp");

        await File.WriteAllTextAsync(abandoned, string.Empty, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(fresh, string.Empty, TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(abandoned, DateTime.UtcNow.AddHours(-1));

        await CreateCache().SweepAsync(CancellationToken.None);

        FileSystemWebViewRenderCache next = CreateCache();

        Assert.Null(await next.GetRenderAsync("/view:en:old", CancellationToken.None));
        Assert.NotNull(await next.GetRenderAsync("/view:en:new", CancellationToken.None));
        Assert.NotNull(await next.GetRenderAsync("/other:en:only", CancellationToken.None));
        Assert.False(File.Exists(abandoned));
        Assert.True(File.Exists(fresh));
    }

    private FileSystemWebViewRenderCache CreateCache()
        => new(Options.Create(new WebViewRenderCacheOptions { DirectoryPath = _folder.Path, ClearOnStartup = false }));

    private static WebCachedViewRender Render()
        => new()
        {
            Html = "<p>cached</p>"u8.ToArray(),
            MetadataJson = "{}"u8.ToArray(),
            InitBindingIds = [7]
        };
}
