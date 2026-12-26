using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Colors;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Serialization;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>Covers Batch 2 wire serialization, coercion, subtree visibility, composite slots, drawers, expanded fields, leave guard and system notifications.</summary>
public sealed partial class UITestPageBatchTwoParityTests
{
    private const string Route = "/batch-two";

    [Fact]
    public void ValidationMessageRoundTripsThroughWireJsonWithPhraseAndSeverity()
    {
        UIValidationMessage keyed = new(UIValidationSeverity.Warning, UIPhrase.Of("form.min", ("count", 4)));
        var keyedJson = JsonSerializer.Serialize(keyed, UIWireJson.Options);
        UIValidationMessage restoredKeyed = JsonSerializer.Deserialize<UIValidationMessage>(keyedJson, UIWireJson.Options);

        Assert.Equal(UIValidationSeverity.Warning, restoredKeyed.Severity);
        Assert.False(restoredKeyed.Message.IsText);
        Assert.Equal("form.min", restoredKeyed.Message.Key);

        UIValidationMessage literal = UIValidationMessage.Error("Value is required.");
        var literalJson = JsonSerializer.Serialize(literal, UIWireJson.Options);
        UIValidationMessage restoredLiteral = JsonSerializer.Deserialize<UIValidationMessage>(literalJson, UIWireJson.Options);

        Assert.Equal(UIValidationSeverity.Error, restoredLiteral.Severity);
        Assert.True(restoredLiteral.Message.IsText);
        Assert.Equal("Value is required.", restoredLiteral.Message.Key);
    }

    [Fact]
    public void ColorVariantAndThemeColorCoerceFromCanonicalStringsAndWireObjects()
    {
        ColorVariant explicitRgb = ColorVariant.FromRgb(0x00, 0x6E, 0x64, ColorAdjustment.None, factor: 0, opacity: 200);
        var rgbServerJson = JsonSerializer.Serialize(explicitRgb, UIWireJson.Options);
        using JsonDocument rgbDoc = JsonDocument.Parse(rgbServerJson);
        var inferredRgb = ObjectToInferredTypesConverter.ToInferredValue(rgbDoc.RootElement);

        Assert.True(RecursiveValueCoercion.TryCoerce(rgbDoc.RootElement, out ColorVariant coercedRgbFromJson));
        Assert.Equal(explicitRgb, coercedRgbFromJson);
        Assert.True(RecursiveValueCoercion.TryCoerce(inferredRgb, out ColorVariant coercedRgbFromDict));
        Assert.Equal(explicitRgb, coercedRgbFromDict);
        Assert.Equal(explicitRgb, CompiledViewWireSerializer.CoerceWireValue(typeof(ColorVariant), inferredRgb));

        ColorVariant paletteVariant = new(ColorName.AstralTeal, ColorAdjustment.Tint, 4, 220);
        var paletteServerJson = JsonSerializer.Serialize(paletteVariant, UIWireJson.Options);
        using JsonDocument paletteDoc = JsonDocument.Parse(paletteServerJson);
        var inferredPalette = ObjectToInferredTypesConverter.ToInferredValue(paletteDoc.RootElement);

        Assert.True(RecursiveValueCoercion.TryCoerce(inferredPalette, out ColorVariant coercedPalette));
        Assert.Equal(paletteVariant, coercedPalette);

        UIThemeColor dualTheme = UIThemeColor.Create(paletteVariant, explicitRgb);
        var themeServerJson = JsonSerializer.Serialize(dualTheme, UIWireJson.Options);
        using JsonDocument themeDoc = JsonDocument.Parse(themeServerJson);
        var inferredTheme = ObjectToInferredTypesConverter.ToInferredValue(themeDoc.RootElement);

        Assert.True(RecursiveValueCoercion.TryCoerce(themeDoc.RootElement, out UIThemeColor coercedThemeFromJson));
        Assert.Equal(dualTheme, coercedThemeFromJson);
        Assert.True(RecursiveValueCoercion.TryCoerce(inferredTheme, out UIThemeColor coercedThemeFromDict));
        Assert.Equal(dualTheme, coercedThemeFromDict);
        Assert.Equal(dualTheme, CompiledViewWireSerializer.CoerceWireValue(typeof(UIThemeColor), inferredTheme));

        BadgeItem badge = new() { Id = "b1", IsContent = true, BadgeTitle = "Live", BadgeColor = dualTheme };
        var badgeJson = JsonSerializer.Serialize(badge, UIWireJson.Options);
        using JsonDocument badgeDoc = JsonDocument.Parse(badgeJson);
        var inferredBadge = ObjectToInferredTypesConverter.ToInferredValue(badgeDoc.RootElement);

        Assert.True(CompiledViewWireSerializer.TryMaterializeItem(inferredBadge, out BadgeItem? materializedBadge));
        Assert.NotNull(materializedBadge);
        Assert.Equal(dualTheme, materializedBadge.BadgeColor);

        using JsonDocument unrelatedDoc = JsonDocument.Parse("""{"title":"Plan"}""");
        Assert.False(RecursiveValueCoercion.TryCoerce(unrelatedDoc.RootElement, out UIThemeColor _));
        Assert.False(RecursiveValueCoercion.TryCoerce(unrelatedDoc.RootElement, out ColorVariant _));
    }

    [Fact]
    public async Task UnloadedOptionalAddonTypeTagsFallbackCleanlyWithoutCrashingDeserialize()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        var bytes = CompiledViewWireSerializer.SerializeToUtf8Bytes(page.View);
        var json = Encoding.UTF8.GetString(bytes);
        var mutated = json.Replace("\"$t\":\"BadgeItem\"", "\"$t\":\"UnloadedOptionalAddonItem\"", StringComparison.Ordinal);

        CompiledView restored = CompiledViewWireSerializer.Deserialize(Encoding.UTF8.GetBytes(mutated));
        Assert.Equal(page.View.Graph.All.Count, restored.Graph.All.Count);
    }

    [Fact]
    public async Task EmptyTemplatePopupAndCollapsibleSlotsFollowLiveSubtreeVisibility()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        BatchTwoController controller = page.Controller<BatchTwoController>();

        // 1. EmptyTemplate slot: hidden while rows exist, shown when empty, hidden when ShowEmptyTemplate is false.
        Assert.False(page.Component("empty-banner").IsVisible);
        controller.Rows.Clear();
        await page.FlushAsync(TestContext.Current.CancellationToken);
        Assert.True(page.Component("empty-banner").IsVisible);

        controller.ShowEmpty = false;
        await page.FlushAsync(TestContext.Current.CancellationToken);
        Assert.False(page.Component("empty-banner").IsVisible);

        controller.ShowEmpty = true;
        controller.Rows.Add(new BatchTwoRow("r1", "Docs"));
        await page.FlushAsync(TestContext.Current.CancellationToken);
        Assert.False(page.Component("empty-banner").IsVisible);

        // 2. FlyoutComponent: Anchor is visible while Content is hidden until opened; clicking anchor toggles IsOpen and fires Open/Close.
        Assert.True(page.Component("flyout-trigger").IsVisible);
        Assert.False(page.Component("flyout-inner").IsVisible);

        _ = await page.Component("flyout-trigger").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(page.Component("flyout-inner").IsVisible);
        Assert.True(controller.FlyoutOpen);
        Assert.Equal(1, controller.FlyoutOpenedCount);

        _ = await page.Component("flyout-trigger").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(page.Component("flyout-inner").IsVisible);
        Assert.False(controller.FlyoutOpen);
        Assert.Equal(1, controller.FlyoutClosedCount);

        // 3. ContextMenu: hidden until accessed via .ContextMenu, suppressed when ShowContextMenu is false, closed after item press.
        Assert.False(page.Component("card-ctx").IsVisible);
        UIClientComponent openedMenu = page.Component("ctx-host").ContextMenu;
        Assert.True(openedMenu.IsVisible);

        UIClientCommandResult ctxClick = await openedMenu.Row("ping").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(ctxClick.Succeeded);
        Assert.Equal(1, controller.Pings);
        Assert.False(page.Component("card-ctx").IsVisible);

        controller.AllowContextMenu = false;
        await page.FlushAsync(TestContext.Current.CancellationToken);
        Assert.False(page.Component("ctx-host").ContextMenu.IsVisible);

        // 4. ExpanderComponent & CollapsiblePanelComponent: body hidden when Expanded == false while HeaderAction / ToggleContent stay visible.
        Assert.True(page.Component("exp-body").IsVisible);
        Assert.True(page.Component("exp-action").IsVisible);
        _ = await page.Component("expander").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(page.Component("exp-body").IsVisible);
        Assert.True(page.Component("exp-action").IsVisible);

        Assert.True(page.Component("panel-body").IsVisible);
        Assert.True(page.Component("panel-bar-text").IsVisible);
        _ = await page.Component("panel").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(page.Component("panel-body").IsVisible);
        Assert.True(page.Component("panel-bar-text").IsVisible);
        Assert.Equal("true", page.Store.Get("panel", "collapsed"));
    }

    [Fact]
    public async Task CompositeSlotUsesCompiledSlotKeyPropertyWhenPropertyNameOmitted()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientRow folderRow = page.Component("tree").Row("n1");
        UIClientRow fileRow = page.Component("tree").Row("n2");

        UIClientComponent? folderSlot = folderRow.Slot(TemplateNames.Node);
        UIClientComponent? fileSlot = fileRow.Slot(TemplateNames.Node);

        Assert.NotNull(folderSlot);
        Assert.NotNull(fileSlot);
        Assert.Equal("folder-node", folderSlot.Id);
        Assert.Equal("file-node", fileSlot.Id);
        Assert.Equal("Specs", folderSlot.Title);
        Assert.Equal("Readme", fileSlot.Title);
    }

    [Fact]
    public async Task SideDrawersExpandedFieldResponsiveAlignmentLeaveAndSystemNotificationWorkEndToEnd()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        BatchTwoController controller = page.Controller<BatchTwoController>();

        // Responsive UIFieldBoxAlignment (typed and wire dictionary coercion).
        Assert.Equal(UIFieldBoxAlignment.Large, page.Component("aligned-box").Get<UIFieldBoxAlignment>(IVisualComponent.AlignWithFieldBoxesProperty));
        page.SetViewportWidth(480);
        Assert.Equal(UIFieldBoxAlignment.Small, page.Component("aligned-box").Get<UIFieldBoxAlignment>(IVisualComponent.AlignWithFieldBoxesProperty));

        IReadOnlyDictionary<string, object?> wireResponsive = new Dictionary<string, object?> { ["base"] = "Small", ["xl"] = "Medium" };
        Assert.True(page.TryResolveResponsive(wireResponsive, out UIFieldBoxAlignment resolvedSmall));
        Assert.Equal(UIFieldBoxAlignment.Small, resolvedSmall);

        // At phone width (480 px < Md), LeftSide is a closed overlay drawer until opened.
        Assert.False(page.IsDrawerOpen(UISide.Left));
        Assert.False(page.Component("drawer-label").IsVisible);

        UIClientCommandResult openByButton = await page.Component("open-left-drawer").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(openByButton.Succeeded);
        Assert.True(page.IsDrawerOpen(UISide.Left));
        Assert.True(page.Component("drawer-label").IsVisible);
        Assert.Equal(1, controller.DrawerOpenedCount);

        // Crossing back to desktop width refits and closes the overlay drawer while standing the side in its column.
        page.SetViewportWidth(1600);
        Assert.False(page.IsDrawerOpen(UISide.Left));
        Assert.True(page.Component("drawer-label").IsVisible);

        page.SetViewportWidth(480);
        _ = await page.OpenDrawerAsync(UISide.Left, TestContext.Current.CancellationToken);
        Assert.True(page.IsDrawerOpen(UISide.Left));
        Assert.Equal(2, controller.DrawerOpenedCount);
        page.CloseDrawer(UISide.Left);
        Assert.False(page.IsDrawerOpen(UISide.Left));

        // ExpandFieldEffect tracking.
        Assert.Null(page.ExpandedField);
        Assert.False(page.IsFieldExpanded("notes-area"));
        _ = await page.Component("expand-notes").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("notes-area", page.ExpandedFieldId);
        Assert.True(page.IsFieldExpanded("notes-area"));
        Assert.True(page.Component("notes-area").IsExpanded);
        page.CloseExpandedField();
        Assert.Null(page.ExpandedFieldId);
        Assert.False(page.Component("notes-area").IsExpanded);

        // RequestLeaveAsync + ShowSystemNotificationEffect action & address navigation.
        UIClientCommandResult cleanLeave = await page.RequestLeaveAsync("/other", TestContext.Current.CancellationToken);
        NavigateEffect navigated = Assert.IsType<NavigateEffect>(Assert.Single(cleanLeave.Effects));
        Assert.Equal("/other", navigated.Request.Route);

        controller.SetDirty(true);
        await page.FlushAsync(TestContext.Current.CancellationToken);
        Assert.True(page.HoldsUnsavedWork);

        _ = await page.Component("notify-system").ClickAsync(TestContext.Current.CancellationToken);
        ShowSystemNotificationEffect awayToast = page.EffectsOf<ShowSystemNotificationEffect>()[^1];
        UIClientCommandResult guardedFollow = await page.PressNotificationActionAsync(awayToast, TestContext.Current.CancellationToken);
        ConfirmLeaveEffect confirm = Assert.IsType<ConfirmLeaveEffect>(Assert.Single(guardedFollow.Effects));
        Assert.Equal("/inbox", confirm.Target);

        _ = await page.Component("notify-here").ClickAsync(TestContext.Current.CancellationToken);
        ShowSystemNotificationEffect hereToast = page.EffectsOf<ShowSystemNotificationEffect>()[^1];
        UIClientCommandResult actionResult = await page.PressNotificationActionAsync(hereToast, TestContext.Current.CancellationToken);
        Assert.True(actionResult.Succeeded);
        Assert.Equal(1, controller.NotificationActionsRun);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new BatchTwoController()),
            application => application.Route<BatchTwoView, BatchTwoController>(Route)
        );

    internal sealed class BatchTwoRow(string id, string title) : RecursiveObservable, IBindableItem
    {
        public string Id { get; } = id;

        public string Title { get; } = title;
    }

    internal sealed partial class BatchTwoController : UIControllerBase
    {
        [RecursiveMember(false)]
        public RecursiveCollection<BatchTwoRow> Rows { get; } = [new("r1", "Docs")];

        [RecursiveMember(false)]
        public RecursiveCollection<TreeNode> Nodes { get; } =
        [
            new TreeNode { Id = "n1", Title = "Specs", Kind = "folder", IsContent = true },
            new TreeNode { Id = "n2", Title = "Readme", Kind = "file", IsContent = true }
        ];

        [RecursiveMember(false)]
        public RecursiveCollection<BadgeItem> Badges { get; } =
        [
            new BadgeItem { Id = "b0", IsContent = true, BadgeTitle = "Ready" }
        ];

        [RecursiveMember]
        public partial bool ShowEmpty { get; set; } = true;

        [RecursiveMember]
        public partial bool FlyoutOpen { get; set; }

        [RecursiveMember]
        public partial bool AllowContextMenu { get; set; } = true;

        public int FlyoutOpenedCount { get; private set; }

        public int FlyoutClosedCount { get; private set; }

        public int Pings { get; private set; }

        public int DrawerOpenedCount { get; private set; }

        public int NotificationActionsRun { get; private set; }

        public void SetDirty(bool dirty)
            => HoldsUnsavedWork = dirty;

        [UICommand]
        public void OnFlyoutOpen()
            => FlyoutOpenedCount++;

        [UICommand]
        public void OnFlyoutClose()
            => FlyoutClosedCount++;

        [UICommand]
        public void Ping()
            => Pings++;

        [UICommand]
        public void OnLeftDrawerOpen()
            => DrawerOpenedCount++;

        [UICommand]
        public static UICommandResult ExpandNotes()
            => UICommandResult.Ok([new ExpandFieldEffect("notes-area")]);

        [UICommand]
        public static UICommandResult NotifyElsewhere()
            => UICommandResult.Ok([new ShowSystemNotificationEffect("New mail", "Open inbox") { Address = "/inbox", AddressTitle = "Open", Action = new UINotificationAction("Ack", nameof(AckNotification)) }]);

        [UICommand]
        public static UICommandResult NotifyInPlace()
            => UICommandResult.Ok([new ShowSystemNotificationEffect("Task done") { Address = Route, Action = new UINotificationAction("Ack", nameof(AckNotification)) }]);

        [UICommand]
        public void AckNotification()
            => NotificationActionsRun++;
    }

    internal sealed class BatchTwoView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.batch-two";

        protected override IVisualComponent? CreateHeader()
            => new StackPanelComponent()
                .AddChild(new ButtonComponent("open-left-drawer").SetTitle("Menu").SetOpensDrawer(UISide.Left));

        protected override IVisualComponent? CreateLeftSide()
            => new ContainerComponent("left-drawer")
                .OnDrawerOpen(nameof(BatchTwoController.OnLeftDrawerOpen))
                .AddChild(new TextComponent("drawer-label").SetTitle("Navigation"));

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent("badges-host")
                    .BindItems<BatchTwoController>(static x => x.Badges)
                    .SetTemplate(new BadgeComponent().BindTitle(nameof(BadgeItem.BadgeTitle), UIBindingScope.Relative))
                )
                .AddChild(new StackPanelComponent("aligned-box")
                    .SetAlignWithFieldBoxes(UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.Small, md: UIFieldBoxAlignment.Large))
                )
                .AddChild(new ItemsViewComponent("items")
                    .BindItems<BatchTwoController>(static x => x.Rows)
                    .BindShowEmptyTemplate<BatchTwoController>(static x => x.ShowEmpty)
                    .SetTemplate(new TextComponent().BindTitle(nameof(BatchTwoRow.Title), UIBindingScope.Relative).AsContent(ITextBaseComponent.TitleProperty))
                    .SetEmptyTemplate(new TextComponent("empty-banner").SetTitle("Nothing here"))
                )
                .AddChild(new FlyoutComponent("flyout")
                    .BindIsOpen<BatchTwoController>(static x => x.FlyoutOpen)
                    .OnOpen(nameof(BatchTwoController.OnFlyoutOpen))
                    .OnClose(nameof(BatchTwoController.OnFlyoutClose))
                    .SetAnchor(new ButtonComponent("flyout-trigger").SetTitle("Filters"))
                    .SetContent(new TextComponent("flyout-inner").SetTitle("Flyout body"))
                )
                .AddChild(new SurfaceComponent("ctx-host")
                    .BindShowContextMenu<BatchTwoController>(static x => x.AllowContextMenu)
                    .SetContent(new TextComponent().SetTitle("Right click me"))
                    .SetContextMenu(new MenuComponent("card-ctx")
                        .AddItem(new MenuItem { Id = "ping", Title = "Ping", IsContent = true })
                        .OnItemClick(nameof(BatchTwoController.Ping))
                    )
                )
                .AddChild(new ExpanderComponent("expander")
                    .ConfigureDefaultHeader(header => header.SetTitle("Details"))
                    .SetHeaderAction(new ButtonComponent("exp-action").SetTitle("Action"))
                    .SetContent(new TextComponent("exp-body").SetTitle("Expanded content"))
                )
                .AddChild(new CollapsiblePanelComponent("panel")
                    .SetToggleContent(new TextComponent("panel-bar-text").SetTitle("Panel header"))
                    .SetContent(new TextComponent("panel-body").SetTitle("Panel body"))
                )
                .AddChild(new TreeComponent("tree")
                    .BindItems<BatchTwoController>(static x => x.Nodes)
                    .AddNodeKind("folder", new TreeNodeComponent(binds: true, id: "folder-node"))
                    .AddNodeKind("file", new TreeNodeComponent(binds: true, id: "file-node"))
                )
                .AddChild(new TextAreaComponent("notes-area")
                    .SetTitle("Notes")
                    .SetExpandable()
                )
                .AddChild(new ButtonComponent("expand-notes")
                    .SetTitle("Expand")
                    .OnClick(nameof(BatchTwoController.ExpandNotes))
                )
                .AddChild(new ButtonComponent("notify-system")
                    .SetTitle("Notify away")
                    .OnClick(nameof(BatchTwoController.NotifyElsewhere))
                )
                .AddChild(new ButtonComponent("notify-here")
                    .SetTitle("Notify here")
                    .OnClick(nameof(BatchTwoController.NotifyInPlace))
                );
    }
}
