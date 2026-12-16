using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// A session's language switched by a command is the command's at once, tells the controller once and switches the page; the
/// page's own switch tells the controller without an effect back.
/// </summary>
public sealed class UILanguageSwitchTests
{
    private const string Route = "/language";

    [Fact]
    public async Task ACommandShouldSeeTheLanguageItSwitchedToAndThePageShouldBeTold()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost, "tab-1");
        UILanguageTestController controller = Assert.IsType<UILanguageTestController>(resolution.Runtime!.Controller);

        UICommandExecutionResult result = await InvokeAsync(testHost, resolution, nameof(UILanguageTestController.SwitchToRussian));

        Assert.True(result.Command.Success);
        Assert.Equal("ru", controller.LanguageAfterUpdate);
        Assert.Equal("Карты", controller.TranslatedAfterUpdate);
        Assert.Equal([("en", "ru")], controller.LanguageChanges);

        // The hub keeps the handle the attach answered with, and the runtime answers for the very same object.
        Assert.Same(resolution.Handle, resolution.Runtime.Handle);
        Assert.Equal("ru", resolution.Handle.Session.Language);

        UserSessionState? stored = await testHost.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(resolution.Handle.Session.SessionId, TestContext.Current.CancellationToken);
        Assert.Equal("ru", stored!.Language);

        (UIHandle handle, UICommandExecutionResult pushed) = Assert.Single(testHost.Services.GetRequiredService<UITestUpdateSink>().CommandResults);
        SetLanguageEffect effect = Assert.IsType<SetLanguageEffect>(Assert.Single(pushed.Command.Effects));

        Assert.Same(resolution.Handle, handle);
        Assert.Equal("ru", effect.Language);
    }

    [Fact]
    public async Task TheSameLanguageShouldTellNoOne()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost, "tab-1");
        UILanguageTestController controller = Assert.IsType<UILanguageTestController>(resolution.Runtime!.Controller);

        _ = await InvokeAsync(testHost, resolution, nameof(UILanguageTestController.SwitchToEnglish));

        Assert.Empty(controller.LanguageChanges);
        Assert.Empty(testHost.Services.GetRequiredService<UITestUpdateSink>().CommandResults);
    }

    /// <summary>The hook's failure is the controller's to report; the language did switch and the command goes on.</summary>
    [Fact]
    public async Task AHookThatFailsShouldGoToTheHandlerAndLeaveTheSwitch()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost, "tab-1");
        UILanguageTestController controller = Assert.IsType<UILanguageTestController>(resolution.Runtime!.Controller);
        controller.ThrowFromHook = true;

        UICommandExecutionResult result = await InvokeAsync(testHost, resolution, nameof(UILanguageTestController.SwitchToRussian));

        Assert.True(result.Command.Success);
        Assert.Equal("LanguageChanged", controller.FailedOperation);
        Assert.Equal("ru", resolution.Handle.Session.Language);
        _ = Assert.Single(testHost.Services.GetRequiredService<UITestUpdateSink>().CommandResults);
    }

    /// <summary>Under <c>PerClient</c> two tabs share the runtime: it hears the switch once, and the other tab's page follows too.</summary>
    [Fact]
    public async Task ASharedRuntimeShouldHearOnceAndSwitchEveryTab()
    {
        using UITestHost testHost = CreateHost(application => _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerClient));
        RuntimeResolution first = await AttachAsync(testHost, "tab-1");
        RuntimeResolution second = await AttachAsync(testHost, "tab-2");
        UILanguageTestController controller = Assert.IsType<UILanguageTestController>(first.Runtime!.Controller);

        Assert.Same(first.Runtime, second.Runtime);

        _ = await InvokeAsync(testHost, second, nameof(UILanguageTestController.SwitchToRussian));

        Assert.Equal("ru", second.Handle.Session.Language);
        Assert.Equal("ru", first.Handle.Session.Language);
        Assert.Equal([("en", "ru")], controller.LanguageChanges);

        IReadOnlyList<(UIHandle Handle, UICommandExecutionResult Result)> pushed = testHost.Services.GetRequiredService<UITestUpdateSink>().CommandResults;

        Assert.Equal(2, pushed.Count);
        Assert.All(pushed, entry => Assert.IsType<SetLanguageEffect>(Assert.Single(entry.Result.Command.Effects)));
        Assert.Contains(pushed, entry => ReferenceEquals(entry.Handle, first.Handle));
    }

    /// <summary>The page's own switch — what the hub does — tells the controller as a command runs and sends nothing back.</summary>
    [Fact]
    public async Task ThePagesOwnSwitchShouldTellTheControllerWithoutAnEffect()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost, "tab-1");
        UILanguageTestController controller = Assert.IsType<UILanguageTestController>(resolution.Runtime!.Controller);
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        UserSessionState? written = await store.SetLanguageAsync(resolution.Handle.Session.SessionId, "ru", TestContext.Current.CancellationToken);

        await testHost.Host.ApplySessionChangeAsync(resolution.Handle, written!, TestContext.Current.CancellationToken);

        Assert.Equal("ru", resolution.Handle.Session.Language);
        Assert.Equal([("en", "ru")], controller.LanguageChanges);
        Assert.Empty(testHost.Services.GetRequiredService<UITestUpdateSink>().CommandResults);
        Assert.Null(await store.SetLanguageAsync("no-such-session", "ru", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TheContextShouldTranslateKeysWithArgumentsAndPhrases()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost, "tab-1");
        UIContext context = Assert.IsType<UILanguageTestController>(resolution.Runtime!.Controller).Context;

        Assert.Equal("Cards", context.Translate("page.cards"));
        Assert.Equal("Cards · Roster editor", context.Translate("title", new Dictionary<string, object?> { ["page"] = new UIPhrase("page.cards") }));
        Assert.Equal("3 of 7", context.Translate("positional", 3, 7));
        Assert.Equal("1 file", context.Translate(UIPhrase.Of("files", ("count", 1))));
        Assert.Equal("2 files", context.Translate(UIPhrase.Of("files", ("count", 2))));
    }

    /// <summary>A controller's phrase reaches the page as its key and arguments; the page translates it.</summary>
    [Fact]
    public async Task ABoundPhraseShouldTravelAsItsKeyAndArguments()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost, "tab-1");

        UICommandExecutionResult result = await InvokeAsync(testHost, resolution, nameof(UILanguageTestController.SetHeading));

        Assert.True(result.Changes.IsEmpty);

        ServerValueUIUpdate update = Assert.Single(testHost.Updates.SentTo(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>());

        Assert.Equal(UIPhrase.Of("files", ("count", 2)), update.Value);
    }

    [Fact]
    public void TheMissingWordsShouldBeTheApplicationsWhenReported()
    {
        using UITestHost reported = CreateHost(static application => _ = application.ConfigureLocalization(static options => options.ReportMissingWords = true));
        using UITestHost silent = CreateHost();

        Assert.NotNull(reported.Application.MissingWords);
        Assert.Null(silent.Application.MissingWords);

        _ = reported.Application.Translator.Translate("ru", "only.en.word");

        Assert.Contains(new UIMissingWord("ru", "only.en.word"), reported.Application.MissingWords.Snapshot());
    }

    [Fact]
    public void KeyPrefixesShouldBeCopiedIntoTheApplication()
    {
        using UITestHost testHost = CreateHost(static application => _ = application.ConfigureLocalization(static options => options.KeyPrefixes.Add("page.")));

        Assert.Equal(["page."], testHost.Application.Localization.KeyPrefixes);
        Assert.Contains("page.", testHost.Application.Translator.ListWords("en").KeyPrefixes);
    }

    private static UITestHost CreateHost(Action<UIApplicationBuilder>? configure = null)
        => UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UILanguageTestController()),
            configureApplication: application =>
            {
                _ = application.Route<UILanguageTestView, UILanguageTestController>(Route);
                _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string>
                    {
                        ["page.cards"] = "Cards",
                        ["title"] = "{page} · Roster editor",
                        ["positional"] = "{0} of {1}",
                        ["files.one"] = "{count} file",
                        ["files.other"] = "{count} files"
                    },
                    ["ru"] = new Dictionary<string, string>
                    {
                        ["page.cards"] = "Карты"
                    }
                });

                configure?.Invoke(application);
            }
        );

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost, string tab)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, tab);

    private static Task<UICommandExecutionResult> InvokeAsync(UITestHost testHost, RuntimeResolution resolution, string command)
    {
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.Runtime!.View, command);

        return testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = compiledEvent.Id, DynamicParameters = [] }, TestContext.Current.CancellationToken);
    }
}

internal sealed class UILanguageTestView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.language";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().BindTitle(nameof(UILanguageTestController.Heading)))
            .AddChild(new ButtonComponent().OnClick(nameof(UILanguageTestController.SwitchToRussian)))
            .AddChild(new ButtonComponent().OnClick(nameof(UILanguageTestController.SwitchToEnglish)))
            .AddChild(new ButtonComponent().OnClick(nameof(UILanguageTestController.SetHeading)));
}

/// <summary>Switches its session's language from a command and records what it hears.</summary>
internal sealed partial class UILanguageTestController : UIControllerBase
{
    private readonly Lock _sync = new();
    private readonly List<(string Previous, string Current)> _languageChanges = [];

    [RecursiveMember]
    public partial UIPhrase? Heading { get; set; }

    public string? LanguageAfterUpdate { get; private set; }

    public string? TranslatedAfterUpdate { get; private set; }

    internal bool ThrowFromHook { get; set; }

    public string? FailedOperation { get; private set; }

    /// <summary>Each language change heard: the language before, and the session's inside the hook.</summary>
    public IReadOnlyList<(string Previous, string Current)> LanguageChanges
    {
        get
        {
            lock (_sync)
                return [.. _languageChanges];
        }
    }

    [UICommand]
    internal async Task SwitchToRussian(CancellationToken cancellationToken)
    {
        await Context.UpdateSessionAsync(static session => session with { Language = "ru" }, cancellationToken).ConfigureAwait(false);

        LanguageAfterUpdate = Context.Handle.Session.Language;
        TranslatedAfterUpdate = Context.Translate("page.cards");
    }

    [UICommand]
    internal Task SwitchToEnglish(CancellationToken cancellationToken)
        => Context.UpdateSessionAsync(static session => session with { Language = "en" }, cancellationToken).AsTask();

    [UICommand]
    internal void SetHeading()
        => Heading = UIPhrase.Of("files", ("count", 2));

    protected override Task OnLanguageChangedAsync(string previousLanguage, CancellationToken cancellationToken)
    {
        lock (_sync)
            _languageChanges.Add((previousLanguage, Context.Handle.Session.Language));

        return ThrowFromHook ? throw new InvalidOperationException("The hook failed.") : Task.CompletedTask;
    }

    public override Task<RuntimeExceptionResult> HandleRuntimeExceptionAsync(RuntimeExceptionContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        FailedOperation = context.Operation;

        return base.HandleRuntimeExceptionAsync(context, cancellationToken);
    }
}
