using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Hosting;

namespace NE.Test.Standard.UI.Hosting;

internal sealed class UITestHost : IDisposable, IAsyncDisposable
{
    public required IServiceProvider Services { get; init; }
    public required UIApplication Application { get; init; }
    public required UIHost Host { get; init; }

    public UITestUpdateSink Updates
        => Services.GetRequiredService<UITestUpdateSink>();


    public UITestDownloadStager Downloads
        => Services.GetRequiredService<UITestDownloadStager>();

    public UITestUploadService Uploads
        => Services.GetRequiredService<UITestUploadService>();

    public void Dispose()
    {
        Host.Dispose();

        if (Services is IDisposable disposable)
            disposable.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync().ConfigureAwait(false);

        if (Services is IAsyncDisposable asyncDisposable)
        {
            await asyncDisposable.DisposeAsync().ConfigureAwait(false);
            return;
        }

        if (Services is IDisposable disposable)
            disposable.Dispose();
    }
}
