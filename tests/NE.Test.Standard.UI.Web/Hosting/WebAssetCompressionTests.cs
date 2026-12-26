using System;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Assets;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>An asset whose precompression fails goes out as it is, and the failure is not kept for the next request.</summary>
public sealed class WebAssetCompressionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"ne.test.asset-compression.{Guid.NewGuid():N}");

    public WebAssetCompressionTests()
    {
        _ = Directory.CreateDirectory(_root);
    }

    [Fact]
    public void FailedBuildAnswersNothingAndIsTriedAgain()
    {
        WebAssetCompression compression = new(Options.Create(new UIResponseCompressionOptions()), NullLogger<WebAssetCompression>.Instance);
        WebAssetDescriptor asset = new()
        {
            Key = "test.script",
            Kind = UIWebAssetKind.JavaScript,
            SourceKind = UIWebAssetSourceKind.File,
            Source = "script.js",
            SourceRoot = _root,
            PublicPath = "/_ne/test/script.js",
            Version = "1"
        };

        Assert.Null(compression.Get(asset));

        File.WriteAllText(Path.Combine(_root, "script.js"), new string('a', 4096));

        WebAssetCompression.Compressed? compressed = compression.Get(asset);

        Assert.NotNull(compressed);
        Assert.NotNull(compressed.Brotli);
        Assert.NotNull(compressed.Gzip);
    }

    public void Dispose()
        => Directory.Delete(_root, recursive: true);
}
