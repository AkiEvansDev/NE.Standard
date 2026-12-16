using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// A notification to a user, decided per browser across every page of it: the pages on screen take it while one is, else one page
/// off screen shows it.
/// </summary>
public sealed class UINotifierTests
{
    /// <summary>While the reader looks at one page, another page of the same browser off screen — another route — is not sent it.</summary>
    [Fact]
    public async Task APageOnScreenTakesItAndAHiddenOneOfAnotherRouteDoesNot()
    {
        await using UITestApp app = CreateApp();
        UITestPage chat = await app.OpenAsync("/runtime", static session => session.SignIn("ann"), TestContext.Current.CancellationToken);
        UITestPage notes = await chat.OpenAsync("/runtime-lifecycle", TestContext.Current.CancellationToken);

        await notes.HideAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, await Notifier(app).NotifyUserAsync("ann", new ShowSystemNotificationEffect("New message") { Address = "/runtime" }, TestContext.Current.CancellationToken));
        Assert.Equal("/runtime", Assert.Single(chat.EffectsOf<ShowSystemNotificationEffect>()).Address);
        Assert.Empty(notes.EffectsOf<ShowSystemNotificationEffect>());
    }

    /// <summary>With every page of a browser off screen, one of them shows it, so it sounds once; another browser decides on its own.</summary>
    [Fact]
    public async Task WithNoPageOnScreenOneShowsItAndEachBrowserDecidesOnItsOwn()
    {
        await using UITestApp app = CreateApp();
        UITestPage chat = await app.OpenAsync("/runtime", static session => session.SignIn("ann"), TestContext.Current.CancellationToken);
        UITestPage notes = await chat.OpenAsync("/runtime-lifecycle", TestContext.Current.CancellationToken);
        UITestPage phone = await app.OpenAsync("/runtime", static session => session.SignIn("ann"), TestContext.Current.CancellationToken);

        await chat.HideAsync(TestContext.Current.CancellationToken);
        await notes.HideAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, await Notifier(app).NotifyUserAsync("ann", new ShowSystemNotificationEffect("New message"), TestContext.Current.CancellationToken));
        Assert.Equal(1, chat.EffectsOf<ShowSystemNotificationEffect>().Count + notes.EffectsOf<ShowSystemNotificationEffect>().Count);
        _ = Assert.Single(phone.EffectsOf<ShowSystemNotificationEffect>());
    }

    /// <summary>One shown whether or not the page is on screen goes to one page of a browser, the first on screen.</summary>
    [Fact]
    public async Task OneShownAlwaysGoesToOnePageOfABrowser()
    {
        await using UITestApp app = CreateApp();
        UITestPage first = await app.OpenAsync("/runtime", static session => session.SignIn("ann"), TestContext.Current.CancellationToken);
        UITestPage second = await first.OpenAsync("/runtime-lifecycle", TestContext.Current.CancellationToken);

        Assert.Equal(1, await Notifier(app).NotifyUserAsync("ann", new ShowSystemNotificationEffect("New message") { When = UINotificationWhen.Always }, TestContext.Current.CancellationToken));
        Assert.Equal(1, first.EffectsOf<ShowSystemNotificationEffect>().Count + second.EffectsOf<ShowSystemNotificationEffect>().Count);
    }

    /// <summary>A command belongs to one page's runtime, so a notification to a user offers none; a user with no page open is sent nothing.</summary>
    [Fact]
    public async Task AnActionIsRefusedAndAUserWithNoPageIsSentNothing()
    {
        await using UITestApp app = CreateApp();
        _ = await app.OpenAsync("/runtime", static session => session.SignIn("ann"), TestContext.Current.CancellationToken);

        ShowSystemNotificationEffect withAction = new("New message") { Action = new UINotificationAction(UIPhrase.Text("Open"), nameof(UITestController.Click)) };

        _ = await Assert.ThrowsAsync<ArgumentException>(() => Notifier(app).NotifyUserAsync("ann", withAction, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, await Notifier(app).NotifyUserAsync("bob", new ShowSystemNotificationEffect("New message"), TestContext.Current.CancellationToken));
    }

    // The stored resolver, as an application has: the test startup's own puts every page in one session, and a second browser needs its own.
    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(configureServices: static services => _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>());

    private static IUINotifier Notifier(UITestApp app)
        => app.Services.GetRequiredService<IUINotifier>();
}
