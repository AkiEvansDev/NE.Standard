using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A simulated slow link holds every hub call for its latency before the call is handled, in Development only: anywhere else it is
/// ignored with one warning. It is read from configuration, as a launch profile sets it.
/// </summary>
public sealed class WebHubLatencyTests
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(800);
    private static readonly ProbeHub Hub = new();

    [Fact]
    public async Task InDevelopmentACallIsHandledOnlyOnceTheLatencyHasPassed()
    {
        ManualTime time = new();
        WebHubLatency latency = Create(Latency, Environments.Development, time, new RecordingLogger<WebHubLatency>());
        var handled = false;

        Task<object?> call = latency.InvokeMethodAsync(Invocation(), _ =>
        {
            handled = true;

            return ValueTask.FromResult<object?>("answer");
        }).AsTask();

        Assert.False(call.IsCompleted);
        Assert.False(handled);
        Assert.Equal(Latency, time.Requested);

        time.Fire();

        Assert.Equal("answer", await call.ConfigureAwait(true));
        Assert.True(handled);
    }

    [Fact]
    public void PingBypassesSimulatedLatencyInDevelopment()
    {
        ManualTime time = new();
        WebHubLatency latency = Create(Latency, Environments.Development, time, new RecordingLogger<WebHubLatency>());
        HubInvocationContext ping = new(new CallerContext(), new ServiceCollection().BuildServiceProvider(), Hub, typeof(ProbeHub).GetMethod(nameof(ProbeHub.PingAsync))!, []);

        Task<object?> call = latency.InvokeMethodAsync(ping, _ => ValueTask.FromResult<object?>(null)).AsTask();

        Assert.True(call.IsCompletedSuccessfully);
        Assert.Equal(TimeSpan.Zero, time.Requested);
    }

    [Fact]
    public void OutsideDevelopmentTheLatencyIsIgnoredWithOneWarning()
    {
        RecordingLogger<WebHubLatency> logger = new();
        WebHubLatency latency = Create(Latency, Environments.Production, new ManualTime(), logger);

        Task<object?> first = latency.InvokeMethodAsync(Invocation(), _ => ValueTask.FromResult<object?>("answer")).AsTask();
        Task<object?> second = latency.InvokeMethodAsync(Invocation(), _ => ValueTask.FromResult<object?>("answer")).AsTask();

        Assert.True(first.IsCompletedSuccessfully);
        Assert.True(second.IsCompletedSuccessfully);
        _ = Assert.Single(logger.Warnings);
    }

    [Fact]
    public void NoLatencyHandlesACallAtOnceAndSaysNothing()
    {
        RecordingLogger<WebHubLatency> logger = new();
        WebHubLatency latency = Create(null, Environments.Production, new ManualTime(), logger);

        Assert.True(latency.InvokeMethodAsync(Invocation(), _ => ValueTask.FromResult<object?>(null)).AsTask().IsCompletedSuccessfully);
        Assert.Empty(logger.Warnings);
    }

    [Theory]
    [InlineData("800", 800)]
    [InlineData("00:00:01.5", 1500)]
    public void TheLatencyIsReadAsMillisecondsOrATimeSpan(string text, int milliseconds)
    {
        WebHubOptions options = new();

        options.ReadConfiguration(Configuration(text));

        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), options.SimulatedLatency);
    }

    [Fact]
    public void ALatencyThatIsNoTimeIsRefused()
    {
        WebHubOptions options = new();

        _ = Assert.Throws<InvalidOperationException>(() => options.ReadConfiguration(Configuration("soon")));
    }

    [Fact]
    public void TheHostsConfigurationReachesTheOptions()
    {
        ServiceCollection services = new();

        _ = services.AddLogging();
        _ = services.AddStandardRenderers();
        _ = services.AddSingleton(Configuration("800"));

        WebStartupBuilder.Configure<RenderedViewWebStartup<WebTestRenderView, WebTestRenderController>, RenderedViewUIStartup<WebTestRenderView, WebTestRenderController>>(services);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

        Assert.Equal(Latency, provider.GetRequiredService<IOptions<WebHubOptions>>().Value.SimulatedLatency);
    }

    private static WebHubLatency Create(TimeSpan? latency, string environment, ManualTime time, RecordingLogger<WebHubLatency> logger)
        => new(Options.Create(new WebHubOptions { SimulatedLatency = latency }), time, logger, new HostingEnvironment { EnvironmentName = environment });

    private static IConfiguration Configuration(string latency)
        => new ConfigurationBuilder().AddInMemoryCollection([new KeyValuePair<string, string?>(WebHubOptions.SimulatedLatencyKey, latency)]).Build();

    private static HubInvocationContext Invocation()
        => new(new CallerContext(), new ServiceCollection().BuildServiceProvider(), Hub, typeof(ProbeHub).GetMethod(nameof(ProbeHub.Call))!, []);

    /// <summary>A clock whose one timer goes off when the test says.</summary>
    private sealed class ManualTime : TimeProvider
    {
        private TimerCallback? _callback;
        private object? _state;

        public TimeSpan Requested { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _callback = callback;
            _state = state;
            Requested = dueTime;

            return new StillTimer();
        }

        public void Fire()
            => _callback?.Invoke(_state);

        private sealed class StillTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class ProbeHub : Hub
    {
        public void Call()
        {
        }

        public Task PingAsync() => Task.CompletedTask;
    }

    private sealed class CallerContext : HubCallerContext
    {
        public override string ConnectionId => "connection";

        public override string? UserIdentifier => null;

        public override ClaimsPrincipal? User => null;

        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();

        public override IFeatureCollection Features { get; } = new FeatureCollection();

        public override CancellationToken ConnectionAborted => CancellationToken.None;

        public override void Abort()
        {
        }
    }
}
