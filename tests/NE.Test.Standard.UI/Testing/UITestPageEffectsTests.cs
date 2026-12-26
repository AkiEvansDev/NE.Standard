using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// The test page runs an effect as the browser does: the viewer's close of a dialog raises its close, a show or hide writes its target's
/// visibility, a language the page switches to is told to the session — and a view that compiled with warnings does not open unasked.
/// </summary>
public sealed class UITestPageEffectsTests
{
    private const string Route = "/test-effects";

    [Fact]
    public async Task TheViewersCloseRaisesTheDialogsClose()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        _ = await page.Component("open").ClickAsync(TestContext.Current.CancellationToken);
        _ = await page.Component("cross").ClickAsync(TestContext.Current.CancellationToken);

        Assert.False(page.IsDialogOpen(UITestEffectsView.DialogKey));
        Assert.Equal(1, page.Controller<UITestEffectsController>().Closes);
    }

    [Fact]
    public async Task ADismissRaisesTheDialogsClose()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        _ = await page.Component("open").ClickAsync(TestContext.Current.CancellationToken);

        UIClientCommandResult dismissed = await page.DismissDialogAsync(UITestEffectsView.DialogKey, TestContext.Current.CancellationToken);

        Assert.True(dismissed.Sent);
        Assert.False(page.IsDialogOpen(UITestEffectsView.DialogKey));
        Assert.Equal(1, page.Controller<UITestEffectsController>().Closes);
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => page.DismissDialogAsync(UITestEffectsView.DialogKey, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TheViewersCloseLetsTheDialogsFormEditGo()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent draft = page.Component("draft");

        _ = await page.Component("open").ClickAsync(TestContext.Current.CancellationToken);
        _ = await draft.SetValueAsync("typed", TestContext.Current.CancellationToken);
        _ = await page.Component("cross").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("saved", draft.Value);
    }

    [Fact]
    public async Task ADismissLetsTheDialogsFormEditGo()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent draft = page.Component("draft");

        _ = await page.Component("open").ClickAsync(TestContext.Current.CancellationToken);
        _ = await draft.SetValueAsync("typed", TestContext.Current.CancellationToken);
        _ = await page.DismissDialogAsync(UITestEffectsView.DialogKey, TestContext.Current.CancellationToken);

        Assert.Equal("saved", draft.Value);
    }

    [Fact]
    public async Task AViewWithAdviceAloneOpens()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestEffectsController()),
            application => application.Route<UITestAdvisedView, UITestEffectsController>("/test-advised")
        );

        UITestPage page = await app.OpenAsync("/test-advised", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(UICompileWarningKind.Advisory, Assert.Single(page.CompileWarnings).Kind);
    }

    [Fact]
    public async Task ALanguageThePageSwitchesToReachesTheSession()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        _ = await page.Component("russian").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("ru", page.Language);
        Assert.Equal("en", page.Controller<UITestEffectsController>().PreviousLanguage);
    }

    [Fact]
    public async Task AViewThatCompiledWithWarningsOpensOnlyWhenAllowed()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestEffectsController()),
            application => application.Route<UITestWarnedView, UITestEffectsController>("/test-warned")
        );

        InvalidOperationException refused = await Assert.ThrowsAsync<InvalidOperationException>(() => app.OpenAsync("/test-warned", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("Missing", refused.Message, StringComparison.Ordinal);

        app.AllowsCompileWarnings = true;

        UITestPage page = await app.OpenAsync("/test-warned", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(page.CompileWarnings, warning => warning.Message.Contains("Missing", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TargetedEffectsReturnedFromCommandsAreMatchedByEffectsOf()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        UIClientCommandResult result = await page.Component("targeted").ClickAsync(TestContext.Current.CancellationToken);

        FocusEffect focus = Assert.Single(page.EffectsOf<FocusEffect>());
        ScrollToEffect scrollTo = Assert.Single(page.EffectsOf<ScrollToEffect>());
        CopyToClipboardEffect copy = Assert.Single(page.EffectsOf<CopyToClipboardEffect>());
        ShowImageEffect showImage = Assert.Single(page.EffectsOf<ShowImageEffect>());

        _ = Assert.Single(result.Effects.OfType<FocusEffect>());
        _ = Assert.NotNull(focus.ResolvedTarget);
        _ = Assert.NotNull(scrollTo.ResolvedTarget);
        _ = Assert.NotNull(copy.ResolvedTarget);
        _ = Assert.NotNull(showImage.ResolvedTarget);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestEffectsController()),
            application => application
                .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string> { ["test.effects.title"] = "Effects" },
                    ["ru"] = new Dictionary<string, string> { ["test.effects.title"] = "Эффекты" }
                })
                .Route<UITestEffectsView, UITestEffectsController>(Route)
        );

    private static Task<UITestPage> OpenAsync(UITestApp app)
        => app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
}

internal sealed class UITestEffectsView : UIViewBase, IUIViewDefinition
{
    public const string DialogKey = "test-effects-dialog";

    public static string ViewKey => "test.effects";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent("open").OnClick(nameof(UITestEffectsController.Open)))
            .AddChild(new ButtonComponent("targeted").OnClick(nameof(UITestEffectsController.Targeted)))
            .AddChild(new ImageComponent("photo").SetSource("/img/a.png"))
            .AddChild(new ButtonComponent("russian").InteractOn(EventNames.Click, new SetLanguageEffect("ru")));

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        =>
        [
            new UIDialog
            {
                Key = DialogKey,
                Content = new ContainerComponent()
                    .AddChild(new TextInputComponent("draft").SetFormId(DialogKey).BindValue(nameof(UITestEffectsController.Draft), mode: UIBindingMode.OnSubmit))
                    .AddChild(new ButtonComponent("keep").OnSubmit(DialogKey, nameof(UITestEffectsController.Keep)))
                    .AddChild(new ButtonComponent("cross").InteractOn(EventNames.Click, new CloseDialogEffect(DialogKey) { RaisesClose = true }))
            }
            .OnClose(nameof(UITestEffectsController.Closed))
        ];
}

internal sealed class UITestWarnedView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.effects.warned";

    protected override IVisualComponent CreateContent()
        => new TextComponent().BindTitle("Missing");
}

internal sealed class UITestAdvisedView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.effects.advised";

    protected override IVisualComponent CreateContent()
        => new ButtonComponent("advised").OnClick(nameof(UITestEffectsController.Closed), UIAction.Arg("unused", 1));
}

internal sealed partial class UITestEffectsController : UIControllerBase
{
    public int Closes { get; private set; }

    [RecursiveMember]
    public partial string Draft { get; set; } = "saved";

    [UICommand]
    internal static void Keep()
    {
    }

    public string? PreviousLanguage { get; private set; }

    [UICommand]
    internal static UICommandResult Open()
        => UICommandResult.Ok([new OpenDialogEffect(UITestEffectsView.DialogKey)]);

    [UICommand]
    internal static UICommandResult Targeted()
        => UICommandResult.Ok(
        [
            new FocusEffect("open"),
            new ScrollToEffect("open"),
            CopyToClipboardEffect.ValueOf("open"),
            ShowImageEffect.Of("photo")
        ]);

    [UICommand]
    internal void Closed()
        => Closes++;

    protected override Task OnLanguageChangedAsync(string previousLanguage, CancellationToken cancellationToken)
    {
        PreviousLanguage = previousLanguage;

        return Task.CompletedTask;
    }
}
