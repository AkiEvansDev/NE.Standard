using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using NE.Standard.UI.Application;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Hosting;

namespace NE.Standard.UI.Web.Assets;

/// <summary>Compresses the framework's assets, words tables, and warmed metadata baselines in the background once the host has started.</summary>
internal sealed class WebAssetCompressionStartupTask(
    WebAssetCompression compression,
    IWebAssetRegistry assets,
    UIApplication application,
    IEnumerable<IUIStringsSource> packageStrings) : IHostedService, IDisposable
{
    private readonly CancellationTokenSource _stopping = new();

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (compression.Enabled)
        {
            WebAssetDescriptor[] snapshot = [.. assets.Assets];
            IUIStringsSource[] packages = [.. packageStrings];
            _ = Task.Run(() => WarmAll(snapshot, packages, _stopping.Token), CancellationToken.None);
        }

        return Task.CompletedTask;
    }

    private void WarmAll(WebAssetDescriptor[] snapshot, IUIStringsSource[] packages, CancellationToken cancellationToken)
    {
        compression.Warm(snapshot, cancellationToken);
        WebWordsEndpoint.WarmCompression(application, packages, cancellationToken);
        WebViewMetadataEndpoint.WarmCompression(application, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken)
        => _stopping.CancelAsync();

    public void Dispose()
        => _stopping.Dispose();
}
