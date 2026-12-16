using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// The zone a page reports at its attach is kept on the session, and a controller reads times in it; a zone the host does not
/// know changes nothing, and reads as UTC.
/// </summary>
public sealed class UISessionTimeZoneTests
{
    private const string Berlin = "Europe/Berlin";

    [Fact]
    public async Task TheZoneAnAttachReportsIsKeptOnTheSession()
    {
        using UITestHost testHost = CreateHost();
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        UIViewResolution opened = await ResolveAsync(testHost, sessionId: null, UIViewRequestPhase.Open, timeZone: null);
        var sessionId = opened.Session.SessionId;

        Assert.Null(opened.Session.TimeZone);

        UIViewResolution attached = await ResolveAsync(testHost, sessionId, UIViewRequestPhase.Attach, Berlin);

        Assert.Equal(Berlin, attached.Session.TimeZone);
        Assert.Equal(Berlin, (await store.TryGetAsync(sessionId, TestContext.Current.CancellationToken))!.TimeZone);

        // A page render reports none, and the session keeps what it had.
        UIViewResolution reloaded = await ResolveAsync(testHost, sessionId, UIViewRequestPhase.Open, timeZone: null);

        Assert.Equal(Berlin, reloaded.Session.TimeZone);
    }

    [Fact]
    public async Task AZoneTheHostDoesNotKnowChangesNothing()
    {
        using UITestHost testHost = CreateHost();

        UIViewResolution opened = await ResolveAsync(testHost, sessionId: null, UIViewRequestPhase.Open, timeZone: null);
        UIViewResolution attached = await ResolveAsync(testHost, opened.Session.SessionId, UIViewRequestPhase.Attach, "Mars/Olympus_Mons");

        Assert.Null(attached.Session.TimeZone);
        Assert.Same(TimeZoneInfo.Utc, UITimeZones.Find(attached.Session.TimeZone));
        Assert.Same(TimeZoneInfo.Utc, UITimeZones.Find("Mars/Olympus_Mons"));
    }

    [Fact]
    public async Task AControllerReadsTimesOnTheReadersClock()
    {
        using UITestHost testHost = CreateHost();

        UIViewResolution opened = await ResolveAsync(testHost, sessionId: null, UIViewRequestPhase.Open, timeZone: null);
        UIViewResolution attached = await ResolveAsync(testHost, opened.Session.SessionId, UIViewRequestPhase.Attach, Berlin, UIControllerNavigatedTests.Route);
        RuntimeResolution runtime = await testHost.Host.AttachRuntimeAsync(attached, "tab", TestContext.Current.CancellationToken);

        UITestNavigatedController controller = Assert.IsType<UITestNavigatedController>(runtime.Runtime!.Controller);

        // Berlin is an hour ahead of UTC in January.
        Assert.Equal(new DateTime(2026, 1, 15, 13, 0, 0, DateTimeKind.Unspecified), controller.NoonOnTheReadersClock);
    }

    [Fact]
    public void AnUnspecifiedInstantIsReadAsUtc()
    {
        TimeZoneInfo plusThree = TimeZoneInfo.CreateCustomTimeZone("Test/PlusThree", TimeSpan.FromHours(3), "Plus three", "Plus three");

        DateTime local = UITimeZones.ToLocalTime(plusThree, new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Unspecified));

        Assert.Equal(new DateTime(2026, 3, 1, 13, 0, 0), local);
        Assert.Equal(DateTimeKind.Unspecified, local.Kind);
    }

    /// <summary>
    /// A day begins at the first moment the clock reads it: past a skipped midnight, at the first of a doubled one, and at its offset
    /// on an ordinary day.
    /// </summary>
    [Fact]
    public void ADayBeginsAtTheFirstMomentTheClockReadsIt()
    {
        // Three hours behind UTC; daylight time from 8 September at midnight (the clock jumps to 01:00) to 6 April at 01:00 daylight
        // time (the clock goes back to 00:00, so midnight comes twice).
        TimeZoneInfo.AdjustmentRule rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            DateTime.MinValue.Date,
            DateTime.MaxValue.Date,
            TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 9, 8),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 1, 0, 0), 4, 6)
        );

        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("Test/Southern", TimeSpan.FromHours(-3), "Southern", "Southern standard", "Southern daylight", [rule]);

        Assert.Equal(new DateTime(2026, 9, 8, 3, 0, 0, DateTimeKind.Utc), UITimeZones.StartOfDayUtc(zone, new DateOnly(2026, 9, 8)));
        Assert.Equal(new DateTime(2026, 4, 6, 2, 0, 0, DateTimeKind.Utc), UITimeZones.StartOfDayUtc(zone, new DateOnly(2026, 4, 6)));
        Assert.Equal(new DateTime(2026, 1, 10, 2, 0, 0, DateTimeKind.Utc), UITimeZones.StartOfDayUtc(zone, new DateOnly(2026, 1, 10)));
        Assert.Equal(new DateTime(2026, 6, 10, 3, 0, 0, DateTimeKind.Utc), UITimeZones.StartOfDayUtc(zone, new DateOnly(2026, 6, 10)));
        Assert.Equal(DateTimeKind.Utc, UITimeZones.StartOfDayUtc(zone, new DateOnly(2026, 6, 10)).Kind);
    }

    private static UITestHost CreateHost()
        => UIControllerNavigatedTests.CreateHost(UIRuntimeLifetime.PerWindow, configure: null, configureServices: static services =>
        {
            _ = services.AddSingleton<IUserSessionStore, UserSessionMemoryStore>();
            _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
        });

    private static Task<UIViewResolution> ResolveAsync(UITestHost testHost, string? sessionId, UIViewRequestPhase phase, string? timeZone, string route = "/static")
        => testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = route },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab", TimeZone = timeZone },
            phase,
            TestContext.Current.CancellationToken
        );
}
