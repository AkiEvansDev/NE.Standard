using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Files;
using NE.Standard.UI.Items;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>Covers Phase 1 review fixes across key chords, comparisons, routing, sessions, file bounds, runtime gates, and view compilation.</summary>
public sealed class PhaseOneReviewRegressionTests
{
    [Fact]
    public void KeyChordRejectsUnknownModifiersAndMultipleKeysWhileAcceptingValidChords()
    {
        Assert.False(UIKeyChord.TryParse("Ctrl+Shfit+S", out _));
        Assert.False(UIKeyChord.TryParse("A+B", out _));
        Assert.False(UIKeyChord.TryParse("Ctrl+", out _));
        Assert.False(UIKeyChord.TryParse("+", out _));

        Assert.True(UIKeyChord.TryParse("Ctrl+Shift+S", out UIKeyChord save));
        Assert.True(save.Ctrl);
        Assert.True(save.Shift);
        Assert.Equal("KeyS", save.Code);
        Assert.Equal("ctrl+shift+KeyS", save.Key);

        Assert.True(UIKeyChord.TryParse("Ctrl+/", out UIKeyChord help));
        Assert.Equal("Slash", help.Code);
    }

    [Fact]
    public void ComparisonEvaluatorComparesEnumsByWireNameAndHandlesFloatAndDecimalNumbers()
    {
        Assert.True(UIComparisonEvaluator.Evaluate(UIVisibility.Hidden, UIComparisonOperator.Equal, "Hidden"));
        Assert.False(UIComparisonEvaluator.Evaluate(UIVisibility.Hidden, UIComparisonOperator.Equal, "1"));
        Assert.True(UIComparisonEvaluator.Evaluate(1.25f, UIComparisonOperator.Greater, 1.2m));
        Assert.True(UIComparisonEvaluator.Evaluate(2.5m, UIComparisonOperator.LessOrEqual, 2.5f));
    }

    [Fact]
    public void RouteRegistryStripsQueryAndFragmentOnRelativeUris()
    {
        UIRouteDefinition definition = new() { Route = "/notes", ViewKey = "test.notes" };
        UIRouteRegistry registry = new(
        [
            new UIRouteEntry
            {
                Definition = definition,
                GetView = static () => UIViewCompiler.Compile(new DrawerOpenValidView(), typeof(PhaseOneRuntimeController))
            }
        ]);

        Assert.True(registry.TryGet(new Uri("/notes?filter=pinned#top", UriKind.Relative), out UIRouteDefinition? matched));
        Assert.Same(definition, matched);
        Assert.True(registry.TryGet(new Uri("/notes#section", UriKind.Relative), out _));
    }

    [Fact]
    public async Task SplitSessionStoreRemovesMovedSessionsAndSessionStateIgnoresTouchOnlyTimestamps()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        UserSessionMemoryStore backing = new();
        using UserSessionSplitStore split = new(backing);

        DateTime t0 = new(2026, 8, 2, 10, 0, 0, DateTimeKind.Utc);
        UserSessionState initial = new() { SessionId = "sess-2", UserId = "u-2", Language = "en", CreatedAtUtc = t0, LastSeenAtUtc = t0 };
        await split.SaveAsync(initial, ct);

        UserSessionState touched = initial with { LastSeenAtUtc = t0.AddMinutes(4) };
        Assert.True(initial.EqualsIgnoringTouch(touched));
        Assert.False(initial.EqualsIgnoringTouch(initial with { Language = "de" }));

        Assert.True(await split.TryUpdateAsync("sess-2", static s => s with { UserId = null }, ct));
        await split.RemoveAsync("sess-2", ct);
        Assert.Null(await split.TryGetAsync("sess-2", ct));
    }

    [Fact]
    public async Task FileStoreEnforcesStreamingMaxBytesAndLeavesLockedDestinationIntactOnSameVolumeFailure()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var tempRoot = Path.Combine(Path.GetTempPath(), "ne-test-files-" + Guid.NewGuid().ToString("N"));
        try
        {
            ServiceCollection services = new();
            using ServiceProvider provider = services.BuildServiceProvider();

            UIApplicationBuilder builder = new();
            _ = builder.ConfigureFiles(options =>
            {
                options.StorageRoot = tempRoot;
                options.MaxDownloadBytesPerSession = 2048;
            });
            UIApplication application = builder.Build(provider);

            using FileSystemUIFileStore store = new(application);
            var boundedToken = await store.StageDownloadAsync("s-1", "report.csv", "text/csv", static (stream, token) => stream.WriteAsync(new byte[2048], token), ct);

            var outputPath = Path.Combine(tempRoot, "out", "report.csv");
            _ = await Assert.ThrowsAsync<InvalidOperationException>(() => store.TryDeliverDownloadAsync("s-1", boundedToken, outputPath, ct));
            Assert.False(File.Exists(outputPath));

            using MemoryStream stagedBytes = new([1, 2, 3, 4]);
            var stagedToken = await store.StageDownloadAsync("s-2", "note.txt", "text/plain", stagedBytes, ct);
            var lockedPath = Path.Combine(tempRoot, "out", "locked.txt");

            if (OperatingSystem.IsWindows())
            {
                _ = Directory.CreateDirectory(Path.GetDirectoryName(lockedPath)!);
                await File.WriteAllBytesAsync(lockedPath, [8, 8], ct);

                using (FileStream hold = new(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    _ = await Assert.ThrowsAnyAsync<Exception>(() => store.TryDeliverDownloadAsync("s-2", stagedToken, lockedPath, ct));
                }

                Assert.Equal([8, 8], await File.ReadAllBytesAsync(lockedPath, ct));
            }
            else
            {
                // POSIX FileShare.None is advisory and allows atomic rename replacement, whereas an existing directory fails with EISDIR.
                _ = Directory.CreateDirectory(lockedPath);
                var keepPath = Path.Combine(lockedPath, "keep.txt");
                await File.WriteAllBytesAsync(keepPath, [8, 8], ct);

                _ = await Assert.ThrowsAnyAsync<Exception>(() => store.TryDeliverDownloadAsync("s-2", stagedToken, lockedPath, ct));
                Assert.Equal([8, 8], await File.ReadAllBytesAsync(keepPath, ct));
            }

            Assert.Equal(0, store.Count);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void HandwrittenSettersClearNonOptionalBindingsWhileKeepingOptionalOptionsBindings()
    {
        SelectComponent select = new SelectComponent("sel")
            .SetOptions([new OptionItem { Id = "a", Title = "Alpha" }])
            .BindOptions("DynamicOptions", optional: true);
        Assert.NotNull(select.Items);
        _ = Assert.Single(select.Bindings);

        SliderComponent slider = new SliderComponent("sld")
            .BindMin("MinVal")
            .BindMax("MaxVal")
            .BindStep("StepVal")
            .BindEndValue("EndVal")
            .BindMinDistance("DistVal")
            .SetRange(0, 10)
            .SetStep(2)
            .SetMinDistance(2)
            .SetEndValue(6);
        Assert.Empty(slider.Bindings);

        MultiSelectComponent multi = new MultiSelectComponent("ms").BindMaxSelected("Cap").SetMaxSelected(4);
        Assert.Empty(multi.Bindings);

        TextAreaComponent area = new TextAreaComponent("ta")
            .BindRows("Lines")
            .BindMaxRows("MaxLines")
            .SetRows(4)
            .SetAutoGrow(6);
        Assert.Empty(area.Bindings);

        NumberInputComponent num = new NumberInputComponent("num").BindAllowDecimals("Allow").SetAllowDecimals(false);
        Assert.Empty(num.Bindings);

        SearchComponent search = new SearchComponent("srch").BindMinSearchLength("MinLen").SetMinSearchLength(2);
        Assert.Empty(search.Bindings);
    }

    [Fact]
    public void ImpliedValuesImageLazyDrawerOpenAndNestedMenusCompileAndValidateCleanly()
    {
        ImageComponent defaultImg = new("img-default");
        ImageComponent eagerImg = new ImageComponent("img-eager").SetLazy(false);
        Assert.Null(defaultImg.Lazy);
        Assert.False(eagerImg.Lazy);

        TabsComponent tabs = new TabsComponent("tabs")
            .AddTab("first", "First", new TextComponent())
            .AddTab("second", "Second", new TextComponent());
        Assert.Null(tabs.SelectedKey);

        ContainerComponent host = new ContainerComponent()
            .SetDefaults<TabsComponent>(static t => t.SetSelectedKey("second"))
            .SetDefaults<MultiSelectComponent>(static m => m.SetBadgeVariant(UIBadgeVariant.Danger))
            .SetDefaults<MenuComponent>(static m => m.SetDrawerPin(true))
            .AddChild(tabs)
            .AddChild(new MultiSelectComponent("filter-btn").SetVariant(UIMultiSelectVariant.Button))
            .AddChild(new MenuComponent("root-menu"));

        CustomDirectView customView = new(host);
        CompiledView compiled = UIViewCompiler.Compile(customView, null);

        Assert.True(compiled.State.TryGetValue(compiled.Graph.GetRequiredComponentId("tabs"), ISelectedKeyComponent.SelectedKeyProperty, out CompiledUIPropertyValue? selectedTab));
        Assert.Equal("second", selectedTab.Value);

        Assert.True(compiled.State.TryGetValue(compiled.Graph.GetRequiredComponentId("filter-btn"), ITextBaseComponent.BadgeVariantProperty, out CompiledUIPropertyValue? badgeVariant));
        Assert.Equal(UIBadgeVariant.Danger, badgeVariant.Value);

        CompiledView drawerCompiled = UIViewCompiler.Compile(new DrawerOpenValidView(), typeof(PhaseOneRuntimeController));
        Assert.Contains(drawerCompiled.Events.All, static ev => ev.Address.EventName == EventNames.Open);

        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new DrawerOpenOutsideSideView(), typeof(PhaseOneRuntimeController)));
        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new MultipleCroppedImageInputView(), null));
    }

    [Fact]
    public async Task RuntimeRejectsNullOfferForRequiredParameterAndChecksRangeUpdatesAgainstLiveControllerWhenSiblingRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using UITestApp app = UITestApp.Create<PhaseOneTestStartup>();
        UITestPage page = await app.OpenAsync("/phase-one", cancellationToken: ct);

        UIClientCommandResult invalidOffer = await page.Component("offer-missing-arg").ClickAsync(ct);
        Assert.Null(Assert.Single(invalidOffer.Effects.OfType<ShowNotificationEffect>()).Action!.Id);

        UIClientCommandResult optionalOffer = await page.Component("offer-optional-arg").ClickAsync(ct);
        Assert.NotNull(Assert.Single(optionalOffer.Effects.OfType<ShowNotificationEffect>()).Action?.Id);

        PhaseOneRuntimeController controller = page.Controller<PhaseOneRuntimeController>();
        Assert.Equal(2m, controller.Low);
        Assert.Equal(8m, controller.High);

        CompiledView compiled = UIViewCompiler.Compile(new DrawerOpenValidView(), typeof(PhaseOneRuntimeController));
        UIComponentId bandId = compiled.Graph.GetRequiredComponentId("band");
        UIPropertyAddress startAddress = new(bandId, IInputComponent.ValueProperty);
        UIPropertyAddress endAddress = new(bandId, IPeriodInputComponent.EndValueProperty);
        IUIHost runtimeHost = app.Services.GetRequiredService<IUIHost>();

        // [0] Low = 7m is off-step (Step = 2m) and refused; [1] High = 4m must compare against live Low = 2m, not refused 7m.
        _ = await runtimeHost.ProcessChangeSetAsync(controller.Context.Handle, new ClientChangeSet
        {
            Updates =
            [
                new ClientValueUIUpdate { Address = startAddress, Value = 7m },
                new ClientValueUIUpdate { Address = endAddress, Value = 4m }
            ]
        }, ct);
        Assert.Equal(2m, controller.Low);
        Assert.Equal(4m, controller.High);

        // [0] Low = 6m looks forward to [1] High = 9m, which is off-step and refused, so [0] must check against live High = 4m and also refuse.
        _ = await runtimeHost.ProcessChangeSetAsync(controller.Context.Handle, new ClientChangeSet
        {
            Updates =
            [
                new ClientValueUIUpdate { Address = startAddress, Value = 6m },
                new ClientValueUIUpdate { Address = endAddress, Value = 9m }
            ]
        }, ct);
        Assert.Equal(2m, controller.Low);
        Assert.Equal(4m, controller.High);
    }

    private sealed class CustomDirectView(IVisualComponent content) : IUIView
    {
        public string Title => "Custom";
        public IReadOnlyDictionary<string, object?>? TitleArguments => null;
        public UIViewOptions Options => UIViewOptions.Default;
        public IReadOnlyList<UIRegion> Regions { get; } = [new UIRegion { Key = RegionNames.Content, Root = content }];
        public IReadOnlyList<UIDialog> Dialogs => [];
        public IReadOnlyList<UIShortcut> Shortcuts => [];
    }

    private sealed class DrawerOpenValidView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase1.drawer-valid";

        public override UIViewOptions Options => new() { SideDrawers = UISideDrawers.BelowXl };

        protected override IVisualComponent? CreateLeftSide()
            => new ContainerComponent("left-drawer").OnDrawerOpen(nameof(PhaseOneRuntimeController.LoadDrawer));

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ButtonComponent("offer-missing-arg").SetTitle("OfferRequired").OnClick(nameof(PhaseOneRuntimeController.SendInvalidOfferAsync)))
                .AddChild(new ButtonComponent("offer-optional-arg").SetTitle("OfferOptional").OnClick(nameof(PhaseOneRuntimeController.SendOptionalOfferAsync)))
                .AddChild(new SliderComponent("band")
                    .SetIsRange()
                    .SetRange(0m, 10m)
                    .SetStep(2m)
                    .BindValue(nameof(PhaseOneRuntimeController.Low))
                    .BindEndValue(nameof(PhaseOneRuntimeController.High))
                );
    }

    private sealed class DrawerOpenOutsideSideView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase1.drawer-invalid";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent("not-a-drawer").OnDrawerOpen(nameof(PhaseOneRuntimeController.LoadDrawer));
    }

    private sealed class MultipleCroppedImageInputView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase1.image-crop-invalid";

        protected override IVisualComponent CreateContent()
            => new ImageInputComponent("bad-img").SetVariant(UIImageInputVariant.Tiles).SetCrop(UIImageCrop.Square);
    }

    private sealed class PhaseOneTestStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<DrawerOpenValidView, PhaseOneRuntimeController>("/phase-one");
    }
}

internal sealed partial class PhaseOneRuntimeController : UIControllerBase
{
    [RecursiveMember]
    public partial decimal Low { get; set; } = 2m;

    [RecursiveMember]
    public partial decimal High { get; set; } = 8m;

    [UICommand]
    public void LoadDrawer()
    {
    }

    [UICommand]
    public void NeedsNumber(int count)
        => _ = count;

    [UICommand]
    public void TakesOptionalNumber(int count = 4)
        => _ = count;

    [UICommand]
    public Task SendInvalidOfferAsync()
        => Context.SendEffectsAsync([new ShowNotificationEffect("Hello") { Action = new UINotificationAction("Run", nameof(NeedsNumber)) }]);

    [UICommand]
    public Task SendOptionalOfferAsync()
        => Context.SendEffectsAsync([new ShowNotificationEffect("Hello") { Action = new UINotificationAction("Run", nameof(TakesOptionalNumber)) }]);
}
