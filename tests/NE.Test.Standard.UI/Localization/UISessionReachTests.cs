using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Colors;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// A session's language, theme mode and colours reach every runtime of the session: a page another tab shows follows at the switch,
/// its controller told as a command runs, and a runtime kept with no page is told at its next attach — each change once.
/// </summary>
public sealed class UISessionReachTests
{
    private const string First = "/reach-first";
    private const string Second = "/reach-second";

    [Fact]
    public async Task AKeptRuntimeHearsALanguageSwitchedElsewhereAtItsNextAttach()
    {
        using UITestHost testHost = CreateHost();
        var session = await OpenAsync(testHost);

        RuntimeResolution first = await AttachAsync(testHost, session, First, "tab-1");
        UISessionReachTestController kept = Controller(first);

        Assert.True(testHost.Host.DetachRuntime(first.Handle));

        RuntimeResolution second = await AttachAsync(testHost, session, Second, "tab-1");

        _ = await InvokeAsync(testHost, second, nameof(UISessionReachTestController.SwitchToRussian));

        Assert.Equal(["language en → ru"], Controller(second).Heard);
        Assert.Empty(kept.Heard);

        RuntimeResolution back = await AttachAsync(testHost, session, First, "tab-1");

        Assert.Same(first.Runtime, back.Runtime);
        Assert.Equal(["language en → ru"], kept.Heard);

        // Once per change: the next attach finds it heard.
        Assert.True(testHost.Host.DetachRuntime(back.Handle));
        _ = await AttachAsync(testHost, session, First, "tab-1");

        Assert.Equal(["language en → ru"], kept.Heard);
    }

    [Fact]
    public async Task ALiveRuntimeOfAnotherTabHearsAtTheSwitchAndItsPageFollows()
    {
        using UITestHost testHost = CreateHost();
        var session = await OpenAsync(testHost);

        RuntimeResolution other = await AttachAsync(testHost, session, First, "tab-1");
        RuntimeResolution switching = await AttachAsync(testHost, session, Second, "tab-2");

        _ = await InvokeAsync(testHost, switching, nameof(UISessionReachTestController.SwitchToRussian));

        await WaitUntilAsync(() => Controller(other).Heard.Count > 0);

        Assert.Equal(["language en → ru"], Controller(other).Heard);
        Assert.Equal(["language en → ru"], Controller(switching).Heard);
        Assert.Equal("ru", other.Handle.Session.Language);

        SetLanguageEffect pushed = Assert.IsType<SetLanguageEffect>(Assert.Single(PushedTo(testHost, other.Handle)));

        Assert.Equal("ru", pushed.Language);
        _ = Assert.Single(PushedTo(testHost, switching.Handle));
    }

    /// <summary>The hub's half: the page that switched itself is sent nothing back, the session's other page is switched.</summary>
    [Fact]
    public async Task ThePagesOwnSwitchReachesTheSessionsOtherPages()
    {
        using UITestHost testHost = CreateHost();
        var session = await OpenAsync(testHost);
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        RuntimeResolution other = await AttachAsync(testHost, session, First, "tab-1");
        RuntimeResolution switching = await AttachAsync(testHost, session, Second, "tab-2");

        UserSessionState? written = await store.SetLanguageAsync(session, "ru", TestContext.Current.CancellationToken);

        await testHost.Host.ApplySessionChangeAsync(switching.Handle, written!, TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => Controller(other).Heard.Count > 0);

        Assert.Equal(["language en → ru"], Controller(switching).Heard);
        Assert.Equal(["language en → ru"], Controller(other).Heard);
        Assert.Empty(PushedTo(testHost, switching.Handle));
        _ = Assert.IsType<SetLanguageEffect>(Assert.Single(PushedTo(testHost, other.Handle)));
    }

    /// <summary>What the theme switcher does: the store first, then the hub; every runtime of the session hears the mode once.</summary>
    [Fact]
    public async Task AThemeSwitchIsHeardOnceByEveryRuntimeOfTheSession()
    {
        using UITestHost testHost = CreateHost();
        var session = await OpenAsync(testHost);
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        RuntimeResolution kept = await AttachAsync(testHost, session, First, "tab-1");
        Assert.True(testHost.Host.DetachRuntime(kept.Handle));

        RuntimeResolution switching = await AttachAsync(testHost, session, Second, "tab-2");

        UserSessionState? written = await store.SetThemeModeAsync(session, UIThemeMode.Light, TestContext.Current.CancellationToken);

        await testHost.Host.ApplySessionChangeAsync(switching.Handle, written!, TestContext.Current.CancellationToken);

        Assert.Equal(["theme auto → Light"], Controller(switching).Heard);
        Assert.Empty(Controller(kept).Heard);

        _ = await AttachAsync(testHost, session, First, "tab-1");

        Assert.Equal(["theme auto → Light"], Controller(kept).Heard);
    }

    /// <summary>A command writing the theme mode runs the hook inline and switches its page, as the language does.</summary>
    [Fact]
    public async Task ACommandsThemeChangeRunsTheHookAndSwitchesThePage()
    {
        using UITestHost testHost = CreateHost();
        var session = await OpenAsync(testHost);

        RuntimeResolution page = await AttachAsync(testHost, session, First, "tab-1");

        UICommandExecutionResult result = await InvokeAsync(testHost, page, nameof(UISessionReachTestController.SwitchToLight));

        Assert.True(result.Command.Success);
        Assert.Equal(["theme auto → Light"], Controller(page).Heard);
        Assert.Equal(UIThemeMode.Light, Assert.IsType<SetThemeEffect>(Assert.Single(PushedTo(testHost, page.Handle))).Mode);
    }

    /// <summary>Colours are no controller's business: the pages follow, no hook runs.</summary>
    [Fact]
    public async Task ColoursACommandWritesSwitchEveryPageOfTheSessionAndTellNoController()
    {
        using UITestHost testHost = CreateHost();
        var session = await OpenAsync(testHost);

        RuntimeResolution other = await AttachAsync(testHost, session, First, "tab-1");
        RuntimeResolution page = await AttachAsync(testHost, session, Second, "tab-2");

        _ = await InvokeAsync(testHost, page, nameof(UISessionReachTestController.UsePaleColours));

        SetThemeColorsEffect own = Assert.IsType<SetThemeColorsEffect>(Assert.Single(PushedTo(testHost, page.Handle)));
        SetThemeColorsEffect reached = Assert.IsType<SetThemeColorsEffect>(Assert.Single(PushedTo(testHost, other.Handle)));

        Assert.Equal(UISessionReachTestController.Pale, own.Colors);
        Assert.Equal(UISessionReachTestController.Pale, reached.Colors);
        Assert.Equal(UISessionReachTestController.Pale, other.Handle.Session.ThemeColors);
        Assert.Empty(Controller(page).Heard);
        Assert.Empty(Controller(other).Heard);

        // The next render of the session is in them, whatever the resolver answered.
        UIViewResolution rendered = await ResolveAsync(testHost, session, First, UIViewRequestPhase.Open);

        Assert.Equal(UISessionReachTestController.Pale, rendered.Session.ThemeColors);
    }

    /// <summary>A resolver of the application's own is not asked for the colours: a render neither loses nor ignores the stored ones.</summary>
    [Fact]
    public async Task TheColoursAreTheStoresWhateverTheResolverAnswers()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UISessionReachFirstView, UISessionReachTestController>(First, static route => route.AllowAnonymous()));
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        RuntimeResolution page = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, First, "tab-1");
        var session = page.Handle.Session.SessionId;

        _ = await store.SetThemeColorsAsync(session, UISessionReachTestController.Pale, TestContext.Current.CancellationToken);

        RuntimeResolution again = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, First, "tab-2");

        Assert.Equal(UISessionReachTestController.Pale, again.Handle.Session.ThemeColors);
        Assert.Equal(UISessionReachTestController.Pale, (await store.TryGetAsync(session, TestContext.Current.CancellationToken))!.ThemeColors);
    }

    /// <summary>A change to every session of one person — an account's language set elsewhere — reaches their open pages too.</summary>
    [Fact]
    public async Task AChangeToAPersonsSessionsReachesTheirOpenPages()
    {
        using UITestHost testHost = CreateHost();
        var session = await OpenAsync(testHost);

        RuntimeResolution page = await AttachAsync(testHost, session, First, "tab-1");

        _ = await InvokeAsync(testHost, page, nameof(UISessionReachTestController.SignIn));

        var changed = await testHost.Host.UpdateUserSessionsAsync(UISessionReachTestController.Person, static state => state with { Language = "ru" }, TestContext.Current.CancellationToken);

        Assert.Equal(1, changed);

        await WaitUntilAsync(() => Controller(page).Heard.Count > 0);

        Assert.Equal(["language en → ru"], Controller(page).Heard);
        Assert.Equal("ru", page.Handle.Session.Language);
        _ = Assert.IsType<SetLanguageEffect>(Assert.Single(PushedTo(testHost, page.Handle)));
    }

    [Fact]
    public async Task TheStoreKeepsColoursAndNoneIsTheApplicationsPalette()
    {
        UserSessionMemoryStore store = new();
        DateTime now = DateTime.UtcNow;
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        await store.SaveAsync(new UserSessionState { SessionId = "s", Language = "en", CreatedAtUtc = now, LastSeenAtUtc = now }, cancellationToken);

        UserSessionState? written = await store.SetThemeColorsAsync("s", UISessionReachTestController.Pale, cancellationToken);
        UserSessionState? again = await store.SetThemeColorsAsync("s", UIThemeColors.Create(new ColorVariant(ColorName.Photon)), cancellationToken);

        Assert.Equal(UISessionReachTestController.Pale, written!.ThemeColors);
        Assert.Equal(written, again);

        // No colour set is none at all, so a session back on the application's palette compares as one that never left it.
        UserSessionState? cleared = await store.SetThemeColorsAsync("s", new UIThemeColors(), cancellationToken);

        Assert.Null(cleared!.ThemeColors);
        Assert.Null(await store.SetThemeColorsAsync("no-such-session", UISessionReachTestController.Pale, cancellationToken));
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(
            configureServices: static services =>
            {
                _ = services.AddTransient(static _ => new UISessionReachTestController());
                _ = services.AddSingleton<IUserSessionStore, UserSessionMemoryStore>();
                _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
            },
            configureApplication: static application =>
            {
                _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerWindow);
                _ = application.Route<UISessionReachFirstView, UISessionReachTestController>(First, static route => route.AllowAnonymous());
                _ = application.Route<UISessionReachSecondView, UISessionReachTestController>(Second, static route => route.AllowAnonymous());
                _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string> { ["page"] = "Page" },
                    ["ru"] = new Dictionary<string, string> { ["page"] = "Страница" }
                });
            }
        );

    /// <summary>A page render issuing the session every later request presents; answers its id.</summary>
    private static async Task<string> OpenAsync(UITestHost testHost)
        => (await ResolveAsync(testHost, sessionId: null, First, UIViewRequestPhase.Open).ConfigureAwait(false)).Session.SessionId;

    private static Task<UIViewResolution> ResolveAsync(UITestHost testHost, string? sessionId, string route, UIViewRequestPhase phase)
        => testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = route },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = Guid.NewGuid().ToString("N"), ClientWindowId = "tab" },
            phase,
            TestContext.Current.CancellationToken
        );

    private static async Task<RuntimeResolution> AttachAsync(UITestHost testHost, string sessionId, string route, string tab)
    {
        UIViewResolution view = await ResolveAsync(testHost, sessionId, route, UIViewRequestPhase.Attach).ConfigureAwait(false);

        return await testHost.Host.AttachRuntimeAsync(view, tab, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static Task<UICommandExecutionResult> InvokeAsync(UITestHost testHost, RuntimeResolution resolution, string command)
    {
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.Runtime!.View, command);

        return testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = compiledEvent.Id, DynamicParameters = [] }, TestContext.Current.CancellationToken);
    }

    private static UISessionReachTestController Controller(RuntimeResolution resolution)
        => Assert.IsType<UISessionReachTestController>(resolution.Runtime!.Controller);

    /// <summary>The effects pushed to one tab, in the order they went.</summary>
    private static ClientEffect[] PushedTo(UITestHost testHost, UIHandle handle)
        => [.. testHost.Services.GetRequiredService<UITestUpdateSink>().CommandResults.Where(entry => ReferenceEquals(entry.Handle, handle)).SelectMany(static entry => entry.Result.Command.Effects)];

    /// <summary>Waits for what a queued hook does, which runs on the thread pool.</summary>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var started = Stopwatch.GetTimestamp();

        while (!condition())
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), "The queued hook never ran.");

            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}

internal sealed class UISessionReachFirstView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.reach-first";

    protected override IVisualComponent CreateContent()
        => UISessionReachTestController.Buttons();
}

internal sealed class UISessionReachSecondView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.reach-second";

    protected override IVisualComponent CreateContent()
        => UISessionReachTestController.Buttons();
}

/// <summary>Moves its session from commands and records what it hears, with the session its handle carries in the hook.</summary>
internal sealed class UISessionReachTestController : UIControllerBase
{
    public const string Person = "person-1";

    public static readonly UIThemeColors Pale = UIThemeColors.Create(new ColorVariant(ColorName.Photon));

    private readonly Lock _sync = new();
    private readonly List<string> _heard = [];

    public IReadOnlyList<string> Heard
    {
        get
        {
            lock (_sync)
                return [.. _heard];
        }
    }

    public static IVisualComponent Buttons()
        => new StackPanelComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(SwitchToRussian)))
            .AddChild(new ButtonComponent().OnClick(nameof(SwitchToLight)))
            .AddChild(new ButtonComponent().OnClick(nameof(UsePaleColours)))
            .AddChild(new ButtonComponent().OnClick(nameof(SignIn)));

    [UICommand]
    internal Task SignIn(CancellationToken cancellationToken)
        => Context.SignInAsync(Person, cancellationToken: cancellationToken).AsTask();

    [UICommand]
    internal Task SwitchToRussian(CancellationToken cancellationToken)
        => Context.UpdateSessionAsync(static session => session with { Language = "ru" }, cancellationToken).AsTask();

    [UICommand]
    internal Task SwitchToLight(CancellationToken cancellationToken)
        => Context.UpdateSessionAsync(static session => session with { ThemeMode = UIThemeMode.Light }, cancellationToken).AsTask();

    [UICommand]
    internal Task UsePaleColours(CancellationToken cancellationToken)
        => Context.UpdateSessionAsync(static session => session with { ThemeColors = Pale }, cancellationToken).AsTask();

    protected override Task OnLanguageChangedAsync(string previousLanguage, CancellationToken cancellationToken)
    {
        lock (_sync)
            _heard.Add($"language {previousLanguage} → {Context.Handle.Session.Language}");

        return Task.CompletedTask;
    }

    protected override Task OnThemeChangedAsync(UIThemeMode? previousMode, CancellationToken cancellationToken)
    {
        lock (_sync)
            _heard.Add($"theme {Name(previousMode)} → {Name(Context.Handle.Session.ThemeMode)}");

        return Task.CompletedTask;
    }

    private static string Name(UIThemeMode? mode)
        => mode?.ToString() ?? "auto";
}
