using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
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

    [Fact]
    public async Task RowInteractionsScopeOpenDialogFromValueAndTargetedEffectsToTheActingRow()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        UIClientRow secondRow = page.Component("effect-rows").Row("row-2");
        UIClientCommandResult result = await secondRow.Component("row-act").ClickAsync(ct);

        Assert.False(page.IsDialogOpen(UITestEffectsView.RowDialogAKey));
        Assert.True(page.IsDialogOpen(UITestEffectsView.RowDialogBKey));

        FocusEffect resultFocus = Assert.Single(result.Effects.OfType<FocusEffect>());
        _ = Assert.NotNull(resultFocus.ResolvedTarget);
        Assert.Equal<object?>(["row-2"], resultFocus.ResolvedTarget.Value.DynamicParameters);

        FocusEffect recordedFocus = Assert.Single(page.EffectsOf<FocusEffect>());
        _ = Assert.NotNull(recordedFocus.ResolvedTarget);
        Assert.Equal<object?>(["row-2"], recordedFocus.ResolvedTarget.Value.DynamicParameters);
    }

    [Fact]
    public async Task ServerCommandLanguageSwitchRaisesLanguageOrThemeChangedAndRetranslatesRedirectedValidation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        _ = await page.Component("validated-input").SetValueAsync("", ct);
        UIClientCommandResult blocked = await page.Component("submit-validated").ClickAsync(ct);
        Assert.False(blocked.Sent);
        Assert.Equal("Required value", page.Component("validated-error").Title);

        var languageChangeNotified = false;
        page.Changed += change =>
        {
            if (change.LanguageOrThemeChanged)
                languageChangeNotified = true;
        };

        UIClientCommandResult switched = await page.Component("server-russian").ClickAsync(ct);
        Assert.True(switched.Succeeded);
        Assert.Equal("ru", page.Language);
        Assert.True(languageChangeNotified);
        Assert.Equal("Обязательное значение", page.Component("validated-error").Title);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestEffectsController()),
            application => application
                .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string>
                    {
                        ["test.effects.title"] = "Effects",
                        ["test.effects.required"] = "Required value"
                    },
                    ["ru"] = new Dictionary<string, string>
                    {
                        ["test.effects.title"] = "Эффекты",
                        ["test.effects.required"] = "Обязательное значение"
                    }
                })
                .Route<UITestEffectsView, UITestEffectsController>(Route)
        );

    private static Task<UITestPage> OpenAsync(UITestApp app)
        => app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
}

internal sealed class UITestEffectsView : UIViewBase, IUIViewDefinition
{
    public const string DialogKey = "test-effects-dialog";
    public const string RowDialogAKey = "row-dialog-a";
    public const string RowDialogBKey = "row-dialog-b";
    public const string ValidatedFormId = "validated-effects-form";

    public static string ViewKey => "test.effects";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent("open").OnClick(nameof(UITestEffectsController.Open)))
            .AddChild(new ButtonComponent("targeted").OnClick(nameof(UITestEffectsController.Targeted)))
            .AddChild(new ImageComponent("photo").SetSource("/img/a.png"))
            .AddChild(new ButtonComponent("russian").InteractOn(EventNames.Click, new SetLanguageEffect("ru")))
            .AddChild(new ButtonComponent("server-russian").OnClick(nameof(UITestEffectsController.SwitchToRussianAsync)))
            .AddChild(new TextComponent("validated-error"))
            .AddChild(new TextInputComponent("validated-input")
                .SetFormId(ValidatedFormId)
                .BindValue(nameof(UITestEffectsController.RequiredField), mode: UIBindingMode.OnSubmit)
                .Required("test.effects.required", UIValidationTrigger.Submit)
                .ValidationInto("validated-error", ITextBaseComponent.TitleProperty)
            )
            .AddChild(new ButtonComponent("submit-validated").OnSubmit(ValidatedFormId, nameof(UITestEffectsController.Keep)))
            .AddChild(new ItemsViewComponent("effect-rows")
                .BindItems(nameof(UITestEffectsController.Rows))
                .SetTemplate(new ContainerComponent()
                    .AddChild(new TextInputComponent("row-choice").BindValue(nameof(UITestEffectRow.DialogChoice), UIBindingScope.Relative))
                    .AddChild(new TextInputComponent("row-editor"))
                    .AddChild(new ButtonComponent("row-act")
                        .InteractOn(
                            EventNames.Click,
                            OpenDialogEffect.FromValue("row-choice", new Dictionary<string, string>(StringComparer.Ordinal)
                            {
                                ["a"] = RowDialogAKey,
                                ["b"] = RowDialogBKey
                            })
                        )
                        .InteractOn(EventNames.Click, new FocusEffect("row-editor"))
                    )
                )
            );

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
            .OnClose(nameof(UITestEffectsController.Closed)),
            new UIDialog
            {
                Key = RowDialogAKey,
                Content = new TextComponent().SetTitle("Row A Dialog")
            },
            new UIDialog
            {
                Key = RowDialogBKey,
                Content = new TextComponent().SetTitle("Row B Dialog")
            }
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

internal sealed partial class UITestEffectRow(string id, string dialogChoice) : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string DialogChoice { get; set; } = dialogChoice;
}

internal sealed partial class UITestEffectsController : UIControllerBase
{
    public int Closes { get; private set; }

    [RecursiveMember]
    public partial string Draft { get; set; } = "saved";

    [RecursiveMember]
    public partial string RequiredField { get; set; } = "present";

    [RecursiveMember(false)]
    public RecursiveCollection<UITestEffectRow> Rows { get; } =
    [
        new("row-1", "a"),
        new("row-2", "b")
    ];

    [UICommand]
    internal static void Keep()
    {
    }

    [UICommand]
    internal Task SwitchToRussianAsync(CancellationToken cancellationToken)
        => Context.UpdateSessionAsync(static s => s with { Language = "ru" }, cancellationToken).AsTask();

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
