using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A hub call canceled because its socket closed ends quietly at debug rather than as a SignalR dispatcher error or a failed attach.
/// </summary>
public sealed class WebHubDisconnectFilterTests : IAsyncDisposable
{
    private const string SessionSecret = "disconnect-session";
    private const string WaitingRoute = "/waiting";
    private const string FailingRoute = "/failing";

    private static readonly ProbeHub Hub = new();

    private readonly List<HubConnection> _connections = [];
    private WebApplication? _app;

    private WebApplication App => _app ?? throw new InvalidOperationException("The host is not started.");

    [Fact]
    public async Task ACallCanceledByTheConnectionEndsQuietlyAtDebug()
    {
        using CancellationTokenSource aborted = new();
        await aborted.CancelAsync().ConfigureAwait(true);

        RecordingLogger<WebHubDisconnectFilter> logger = new();
        WebHubDisconnectFilter filter = new(logger);

        var synchronous = await filter.InvokeMethodAsync(Invocation(aborted.Token), _ => throw new OperationCanceledException(aborted.Token)).ConfigureAwait(true);
        var asynchronous = await filter.InvokeMethodAsync(Invocation(aborted.Token), async _ =>
        {
            await Task.Yield();
            throw new TaskCanceledException("Connection closed.", null, aborted.Token);
        }).ConfigureAwait(true);

        Assert.Null(synchronous);
        Assert.Null(asynchronous);
        Assert.Empty(logger.Errors);
        Assert.Empty(logger.Warnings);
        Assert.Equal(2, logger.Debugs.Count);
        Assert.All(logger.Debugs, static line => Assert.Contains("closed while 'Call' was running", line, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ACancellationNotFromTheConnectionStillThrows()
    {
        RecordingLogger<WebHubDisconnectFilter> logger = new();
        WebHubDisconnectFilter filter = new(logger);

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => filter.InvokeMethodAsync(Invocation(CancellationToken.None), static _ => throw new OperationCanceledException()).AsTask()).ConfigureAwait(true);

        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task AnAttachAbortedWhenTheConnectionClosesLogsNoErrorAndCountsNoFailure()
    {
        using RecordingLoggerProvider logs = new();
        DisconnectProbe probe = new();
        await StartAsync(logs, probe).ConfigureAwait(true);

        ConcurrentQueue<(string Instrument, long Value, string? Outcome)> measurements = [];
        using MeterListener listener = Listen(App.Services.GetRequiredService<IMeterFactory>(), measurements);

        HubConnection connection = await ConnectAsync(SessionSecret).ConfigureAwait(true);
        Task<JsonElement> attach = AttachAsync(connection, WaitingRoute);

        await probe.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ConfigureAwait(true);
        await connection.StopAsync(CancellationToken.None).ConfigureAwait(true);
        await probe.Canceled.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ConfigureAwait(true);
        await WaitForDebugAsync(logs.Log).ConfigureAwait(true);

        try
        {
            _ = await attach.ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is OperationCanceledException or InvalidOperationException or HubException)
        {
        }

        Assert.Empty(logs.Log.Errors);
        Assert.Contains(logs.Log.Debugs, static line => line.Contains("closed while 'AttachAsync' was running", StringComparison.Ordinal));
        Assert.DoesNotContain(measurements, static entry => entry.Instrument == "ne.ui.web.attaches" && entry.Outcome == "failed");
    }

    [Fact]
    public async Task ACallAbortedDuringSimulatedLatencyLogsNoError()
    {
        using RecordingLoggerProvider logs = new();
        DisconnectProbe probe = new();
        await StartAsync(logs, probe, TimeSpan.FromSeconds(30)).ConfigureAwait(true);

        HubConnection connection = await ConnectAsync(SessionSecret).ConfigureAwait(true);
        Task<JsonElement> attach = AttachAsync(connection, WaitingRoute);

        // Give the invocation a moment to enter WebHubLatency's delay on the server before closing the socket.
        await Task.Delay(50, TestContext.Current.CancellationToken).ConfigureAwait(true);
        await connection.StopAsync(CancellationToken.None).ConfigureAwait(true);
        await WaitForDebugAsync(logs.Log).ConfigureAwait(true);

        try
        {
            _ = await attach.ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is OperationCanceledException or InvalidOperationException or HubException)
        {
        }

        Assert.False(probe.Entered.Task.IsCompleted);
        Assert.Empty(logs.Log.Errors);
        Assert.Contains(logs.Log.Debugs, static line => line.Contains("closed while 'AttachAsync' was running", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AFailedAttachStillCountsFailure()
    {
        using RecordingLoggerProvider logs = new();
        DisconnectProbe probe = new();
        await StartAsync(logs, probe).ConfigureAwait(true);

        ConcurrentQueue<(string Instrument, long Value, string? Outcome)> measurements = [];
        using MeterListener listener = Listen(App.Services.GetRequiredService<IMeterFactory>(), measurements);

        HubConnection connection = await ConnectAsync(SessionSecret).ConfigureAwait(true);

        _ = await Assert.ThrowsAsync<HubException>(() => AttachAsync(connection, FailingRoute)).ConfigureAwait(true);

        _ = Assert.Single(measurements, static entry => entry.Instrument == "ne.ui.web.attaches" && entry.Outcome == "failed" && entry.Value == 1);
    }

    [Fact]
    public async Task PrematureWebSocketDisconnectLogsQuietlyWithoutExceptionWhileUnexpectedDisconnectLogsException()
    {
        using RecordingLoggerProvider logs = new();
        DisconnectProbe probe = new();
        await StartAsync(logs, probe).ConfigureAwait(true);

        using (WebUIHub prematureHub = ActivatorUtilities.CreateInstance<WebUIHub>(App.Services))
        {
            prematureHub.Context = new CallerContext(CancellationToken.None);
            await prematureHub.OnDisconnectedAsync(new WebSocketException(WebSocketError.ConnectionClosedPrematurely)).ConfigureAwait(true);
        }

        Assert.Contains(logs.Log.Entries, static entry => entry.EventId.Id == 20 && entry.Level == LogLevel.Debug);
        Assert.DoesNotContain(logs.Log.Entries, static entry => entry.EventId.Id == 3);

        using (WebUIHub unexpectedHub = ActivatorUtilities.CreateInstance<WebUIHub>(App.Services))
        {
            unexpectedHub.Context = new CallerContext(CancellationToken.None);
            await unexpectedHub.OnDisconnectedAsync(new InvalidOperationException("Unexpected failure.")).ConfigureAwait(true);
        }

        Assert.Contains(logs.Log.Entries, static entry => entry.EventId.Id == 3 && entry.Level == LogLevel.Debug);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (HubConnection connection in _connections)
            await connection.DisposeAsync().ConfigureAwait(false);

        if (_app is not null)
            await _app.DisposeAsync().ConfigureAwait(false);
    }

    private static HubInvocationContext Invocation(CancellationToken connectionAborted)
        => new(new CallerContext(connectionAborted), new ServiceCollection().BuildServiceProvider(), Hub, typeof(ProbeHub).GetMethod(nameof(ProbeHub.Call))!, []);

    private async Task StartAsync(RecordingLoggerProvider logs, DisconnectProbe probe, TimeSpan? simulatedLatency = null)
    {
        _app = WebTestHostStart.Build<DisconnectWebStartup, DisconnectUIStartup>(
            new WebApplicationOptions { EnvironmentName = Environments.Development },
            beforeStartup: services =>
            {
                _ = services.AddLogging(logging =>
                {
                    _ = logging.ClearProviders();
                    _ = logging.SetMinimumLevel(LogLevel.Debug);
                    _ = logging.AddProvider(logs);
                });
                _ = services.AddSingleton(probe);
            },
            services: services =>
            {
                if (simulatedLatency is TimeSpan latency)
                    _ = services.Configure<UIHubOptions>(options => options.SimulatedLatency = latency);
            }
        );

        await WebTestHostStart.StartAsync(_app, SessionSecret).ConfigureAwait(true);
    }

    private static MeterListener Listen(IMeterFactory factory, ConcurrentQueue<(string Instrument, long Value, string? Outcome)> measurements)
    {
        MeterListener listener = new()
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (ReferenceEquals(instrument.Meter.Scope, factory) && instrument.Meter.Name == UIDiagnostics.Name)
                    meterListener.EnableMeasurementEvents(instrument);
            }
        };

        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => measurements.Enqueue((instrument.Name, value, ReadOutcome(tags))));
        listener.Start();

        return listener;
    }

    private static string? ReadOutcome(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        foreach (KeyValuePair<string, object?> tag in tags)
        {
            if (tag.Key == "ne.ui.attach.outcome")
                return tag.Value as string;
        }

        return null;
    }

    private async Task<HubConnection> ConnectAsync(string secret)
    {
        HubConnection connection = WebTestHostStart.CreateConnection(App, secret);

        _connections.Add(connection);

        await connection.StartAsync(CancellationToken.None).ConfigureAwait(true);

        return connection;
    }

    private static Task<JsonElement> AttachAsync(HubConnection connection, string route)
        => connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = "tab-1", Route = route }, CancellationToken.None);

    private static async Task WaitForDebugAsync(RecordingLogger log)
    {
        Stopwatch waited = Stopwatch.StartNew();

        while (!log.Debugs.Any(static line => line.Contains("closed while 'AttachAsync' was running", StringComparison.Ordinal)))
        {
            if (waited.Elapsed > TimeSpan.FromSeconds(5))
                break;

            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(true);
        }
    }

    private sealed class ProbeHub : Hub
    {
        public void Call()
        {
        }
    }

    private sealed class CallerContext(CancellationToken connectionAborted) : HubCallerContext
    {
        public override string ConnectionId => "connection";

        public override string? UserIdentifier => null;

        public override ClaimsPrincipal? User => null;

        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();

        public override IFeatureCollection Features { get; } = new FeatureCollection();

        public override CancellationToken ConnectionAborted => connectionAborted;

        public override void Abort()
        {
        }
    }

    internal sealed class DisconnectProbe
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Canceled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class DisconnectUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<WaitingView, WaitingController>(WaitingRoute);
            _ = application.Route<FailingView, FailingController>(FailingRoute);
        }
    }

    private sealed class DisconnectWebStartup : WebStartupBase<DisconnectUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class WaitingView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.disconnect.waiting";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Waiting"));
    }

    private sealed class FailingView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.disconnect.failing";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Failing"));
    }

    private sealed class WaitingController(DisconnectProbe probe) : UIControllerBase
    {
        protected override async Task OnInitializeAsync(CancellationToken cancellationToken)
        {
            _ = probe.Entered.TrySetResult();

            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _ = probe.Canceled.TrySetResult();
            }
        }
    }

    private sealed class FailingController : UIControllerBase
    {
        protected override Task OnInitializeAsync(CancellationToken cancellationToken)
            => throw new InvalidOperationException("Attach failed.");
    }
}
