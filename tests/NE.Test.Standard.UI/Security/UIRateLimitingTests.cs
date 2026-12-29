using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Security;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Security;
using NE.Standard.UI.Shell.Sessions;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Security;

public sealed class UIRateLimitingTests
{
    [Fact]
    public async Task SignInAttemptLimiterLocksPairResetsOnSuccessAndExpiresAfterLockout()
    {
        ManualTimeProvider clock = new();
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<TimeProvider>(clock),
            configureApplication: application => _ = application.ConfigureSecurity(security =>
            {
                security.SignInAttempts.MaxFailedAttempts = 2;
                security.SignInAttempts.MaxFailedAttemptsPerAddress = 6;
                security.SignInAttempts.MaxFailedAttemptsPerSubject = 6;
                security.SignInAttempts.FailureWindow = TimeSpan.FromMinutes(10);
                security.SignInAttempts.LockoutDuration = TimeSpan.FromMinutes(4);
            })
        );

        IUISignInAttemptLimiter limiter = testHost.Services.GetRequiredService<IUISignInAttemptLimiter>();
        UIConnectionInfo officeA = new() { RemoteAddress = IPAddress.Parse("203.0.113.10") };
        UIConnectionInfo officeAMapped = new() { RemoteAddress = IPAddress.Parse("::ffff:203.0.113.10") };
        UIConnectionInfo officeB = new() { RemoteAddress = IPAddress.Parse("203.0.113.20") };

        // One failure followed by a valid sign-in resets the pair streak.
        Assert.True((await limiter.RecordFailureAsync("Robin", officeA, TestContext.Current.CancellationToken)).Allowed);
        await limiter.RecordSuccessAsync("robin", officeA, TestContext.Current.CancellationToken);
        Assert.True((await limiter.RecordFailureAsync("robin", officeA, TestContext.Current.CancellationToken)).Allowed);

        // Second consecutive failure (even via IPv4-mapped IPv6) locks (robin, officeA), while robin from officeB and mika from officeA remain open.
        UISignInAttemptDecision locked = await limiter.RecordFailureAsync(" ROBIN ", officeAMapped, TestContext.Current.CancellationToken);

        Assert.False(locked.Allowed);
        Assert.Equal(TimeSpan.FromMinutes(4), locked.RetryAfter);
        Assert.False((await limiter.CheckAsync("robin", officeA, TestContext.Current.CancellationToken)).Allowed);
        Assert.True((await limiter.CheckAsync("robin", officeB, TestContext.Current.CancellationToken)).Allowed);
        Assert.True((await limiter.CheckAsync("mika", officeA, TestContext.Current.CancellationToken)).Allowed);

        clock.Advance(TimeSpan.FromMinutes(2));

        UISignInAttemptDecision halfway = await limiter.CheckAsync("robin", officeA, TestContext.Current.CancellationToken);

        Assert.False(halfway.Allowed);
        Assert.Equal(TimeSpan.FromMinutes(2), halfway.RetryAfter);

        clock.Advance(TimeSpan.FromMinutes(2));

        Assert.True((await limiter.CheckAsync("robin", officeA, TestContext.Current.CancellationToken)).Allowed);
    }

    [Fact]
    public async Task SignInAttemptLimiterStopsAddressStuffingSubjectSprayingAndBoundsMemory()
    {
        ManualTimeProvider clock = new();
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<TimeProvider>(clock),
            configureApplication: application => _ = application.ConfigureSecurity(security =>
            {
                security.SignInAttempts.MaxFailedAttempts = 4;
                security.SignInAttempts.MaxFailedAttemptsPerAddress = 4;
                security.SignInAttempts.MaxFailedAttemptsPerSubject = 4;
                security.SignInAttempts.FailureWindow = TimeSpan.FromMinutes(6);
                security.SignInAttempts.LockoutDuration = TimeSpan.FromMinutes(6);
                security.SignInAttempts.MaxTrackedEntries = 4;
            })
        );

        StandardSignInAttemptLimiter limiter = Assert.IsType<StandardSignInAttemptLimiter>(testHost.Services.GetRequiredService<IUISignInAttemptLimiter>());

        // Address credential stuffing: 4 different accounts from one IP locks that IP for a 5th account.
        IPAddress stuffingIp = IPAddress.Parse("198.51.100.2");
        Assert.True((await limiter.RecordFailureAsync("u1", stuffingIp, TestContext.Current.CancellationToken)).Allowed);
        Assert.True((await limiter.RecordFailureAsync("u2", stuffingIp, TestContext.Current.CancellationToken)).Allowed);
        Assert.True((await limiter.RecordFailureAsync("u3", stuffingIp, TestContext.Current.CancellationToken)).Allowed);
        Assert.False((await limiter.RecordFailureAsync("u4", stuffingIp, TestContext.Current.CancellationToken)).Allowed);
        Assert.False((await limiter.CheckAsync("u5", stuffingIp, TestContext.Current.CancellationToken)).Allowed);

        clock.Advance(TimeSpan.FromMinutes(8));

        // Subject password spraying: 4 different IPs attacking one account locks that account for a 5th IP.
        Assert.True((await limiter.RecordFailureAsync("admin", IPAddress.Parse("198.51.100.10"), TestContext.Current.CancellationToken)).Allowed);
        Assert.True((await limiter.RecordFailureAsync("admin", IPAddress.Parse("198.51.100.12"), TestContext.Current.CancellationToken)).Allowed);
        Assert.True((await limiter.RecordFailureAsync("admin", IPAddress.Parse("198.51.100.14"), TestContext.Current.CancellationToken)).Allowed);
        Assert.False((await limiter.RecordFailureAsync("admin", IPAddress.Parse("198.51.100.16"), TestContext.Current.CancellationToken)).Allowed);
        Assert.False((await limiter.CheckAsync("admin", IPAddress.Parse("198.51.100.18"), TestContext.Current.CancellationToken)).Allowed);
    }

    [Fact]
    public async Task RateLimitAttributeRefusesExcessCallsAndTranslatesNotification()
    {
        ManualTimeProvider clock = new();
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<TimeProvider>(clock),
            configureApplication: application => _ = application.Route<UITestRateLimitedView, UITestRateLimitedController>("/limited")
        );

        RuntimeResolution firstCaller = await AttachWithAddressAsync(testHost.Host, "/limited", "tab-1", "conn-1", "203.0.113.40");
        RuntimeResolution secondCaller = await AttachWithAddressAsync(testHost.Host, "/limited", "tab-2", "conn-2", "203.0.113.42");
        UITestRateLimitedController firstController = Assert.IsType<UITestRateLimitedController>(firstCaller.Runtime!.Controller);
        UITestRateLimitedController secondController = Assert.IsType<UITestRateLimitedController>(secondCaller.Runtime!.Controller);

        UICommandRequest sendRequest = new()
        {
            EventId = UITestHostFactory.GetEvent(firstCaller.CompiledView, nameof(UITestRateLimitedController.Send)).Id
        };

        UICommandExecutionResult one = await testHost.Host.ProcessEventAsync(firstCaller.Handle, sendRequest, TestContext.Current.CancellationToken);
        clock.Advance(TimeSpan.FromSeconds(10));
        UICommandExecutionResult two = await testHost.Host.ProcessEventAsync(firstCaller.Handle, sendRequest, TestContext.Current.CancellationToken);
        clock.Advance(TimeSpan.FromSeconds(10));
        UICommandExecutionResult three = await testHost.Host.ProcessEventAsync(firstCaller.Handle, sendRequest, TestContext.Current.CancellationToken);

        Assert.True(one.Command.Success);
        Assert.True(two.Command.Success);
        Assert.False(three.Command.Success);
        Assert.True(three.Refused);
        Assert.Equal(2, firstController.Runs);

        ShowNotificationEffect toast = Assert.Single(three.Command.Effects.OfType<ShowNotificationEffect>());
        Assert.Equal(UIStrings.CommandRateLimited, toast.Message.Key);

        // Another caller's partition is unaffected.
        UICommandExecutionResult other = await testHost.Host.ProcessEventAsync(secondCaller.Handle, sendRequest, TestContext.Current.CancellationToken);
        Assert.True(other.Command.Success);
        Assert.Equal(1, secondController.Runs);

        // Sliding window: 40 s more brings t = 60 s since the first call, freeing exactly one slot while the t = 10 s call still holds the second.
        clock.Advance(TimeSpan.FromSeconds(40));
        UICommandExecutionResult four = await testHost.Host.ProcessEventAsync(firstCaller.Handle, sendRequest, TestContext.Current.CancellationToken);
        UICommandExecutionResult five = await testHost.Host.ProcessEventAsync(firstCaller.Handle, sendRequest, TestContext.Current.CancellationToken);

        Assert.True(four.Command.Success);
        Assert.False(five.Command.Success);
        Assert.True(five.Refused);
        Assert.Equal(3, firstController.Runs);
    }

    [Fact]
    public async Task CommandRateLimiterEvictsUnsaturatedBucketsBeforeSaturatedOnesUnderPartitionFlood()
    {
        ManualTimeProvider clock = new();
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<TimeProvider>(clock),
            configureApplication: application => _ = application.ConfigureSecurity(security => security.MaxRateLimitEntries = 2)
        );

        IUICommandRateLimiter limiter = testHost.Services.GetRequiredService<IUICommandRateLimiter>();
        TimeSpan window = TimeSpan.FromSeconds(60);

        // Saturate "abuser" (2 / 2 allowed; 3rd refused).
        Assert.True((await limiter.AcquireAsync("send", "abuser", 2, window, TestContext.Current.CancellationToken)).Allowed);
        Assert.True((await limiter.AcquireAsync("send", "abuser", 2, window, TestContext.Current.CancellationToken)).Allowed);
        Assert.False((await limiter.AcquireAsync("send", "abuser", 2, window, TestContext.Current.CancellationToken)).Allowed);

        // Flood one-shot unsaturated keys well past MaxRateLimitEntries (2).
        for (var i = 0; i < 6; i++)
            Assert.True((await limiter.AcquireAsync("send", $"ephemeral-{i}", 2, window, TestContext.Current.CancellationToken)).Allowed);

        // Saturated "abuser" bucket was retained rather than evicted by one-shot partitions.
        Assert.False((await limiter.AcquireAsync("send", "abuser", 2, window, TestContext.Current.CancellationToken)).Allowed);
    }

    private static async Task<RuntimeResolution> AttachWithAddressAsync(UIHost host, string route, string windowId, string instanceId, string remoteAddress)
    {
        UIConnectionInfo connection = new() { RemoteAddress = IPAddress.Parse(remoteAddress) };
        UserSessionInitData session = UITestData.AuthenticatedSession(windowId);
        UIViewResolution view = await host.ResolveViewAsync(
            UITestData.Navigation(route),
            new UserSessionInitData
            {
                ConnectionId = instanceId,
                ClientWindowId = windowId,
                Credential = session.Credential,
                Connection = connection
            },
            cancellationToken: TestContext.Current.CancellationToken
        ).ConfigureAwait(true);

        return await host.AttachRuntimeAsync(view, windowId, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _ticks = 1_000_000_000L;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
            => Interlocked.Read(ref _ticks);

        public override DateTimeOffset GetUtcNow()
            => new(2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan delta)
            => _ = Interlocked.Add(ref _ticks, delta.Ticks);
    }

    private sealed class UITestRateLimitedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "Test.RateLimited";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ButtonComponent("send-btn").OnClick(nameof(UITestRateLimitedController.Send)));
    }

    private sealed class UITestRateLimitedController : UIControllerBase
    {
        public int Runs { get; private set; }

        [UICommand]
        [UIRateLimit(2, 60, Partition = UIRateLimitPartition.RemoteAddress)]
        public void Send()
            => Runs++;
    }
}
