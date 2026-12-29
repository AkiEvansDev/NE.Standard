using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Colors;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// End-to-end remote verification of Batch 2 push FIFO ordering, synchronous session-key rotation gating,
/// inbound push fault recording, wire color/validation/responsive serialization, leave guard, drawers, expanded fields,
/// and system notification word prefetching.
/// </summary>
public sealed partial class RemoteBatchTwoIntegrationTests
{
    [Fact]
    public async Task TokenizedPushFollowedByInlinePushAppliesStrictlyInWireArrivalOrder()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<BatchTwoWebStartup, BatchTwoUIStartup>();
        try
        {
            await WebTestHostStart.StartAsync(app);
            TestServer server = app.GetTestServer();
            InterceptingHandlerState intercept = new() { ValueGetDelayMs = 80 };

            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                () => new InterceptingHandler(intercept, server.CreateHandler()),
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);
                List<string?> observedValues = [];
                page.Changed += _ => observedValues.Add(page.Component("payload-text").Title);

                UIClientCommandResult trigger = await page.Component("push-race-btn").ClickAsync(ct);
                Assert.True(trigger.Succeeded);

                using CancellationTokenSource waitCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                waitCts.CancelAfter(TimeSpan.FromSeconds(8));

                while (!string.Equals(page.Component("payload-text").Title, "FINAL-SMALL", StringComparison.Ordinal))
                {
                    await Task.Delay(20, waitCts.Token);
                    await page.FlushAsync(waitCts.Token);
                }

                // Even after waiting past the delayed /_ne/values fetch, the earlier large push never overwrites FINAL-SMALL.
                await Task.Delay(120, ct);
                await page.FlushAsync(ct);

                Assert.Equal("FINAL-SMALL", page.Component("payload-text").Title);
                Assert.Contains(observedValues, static v => v is not null && v.StartsWith("LARGE-", StringComparison.Ordinal));
                Assert.Equal("FINAL-SMALL", observedValues[^1]);
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    [Fact]
    public async Task SessionKeyRotationGateHoldsConcurrentStagedValueFetchesAcrossTabsWithout401()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<BatchTwoWebStartup, BatchTwoUIStartup>();
        try
        {
            await WebTestHostStart.StartAsync(app);
            TestServer server = app.GetTestServer();
            InterceptingHandlerState intercept = new() { SessionKeyDelayMs = 80 };

            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                () => new InterceptingHandler(intercept, server.CreateHandler()),
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page1 = await session.OpenPageAsync("/", cancellationToken: ct);
                UIClientPage page2 = await session.OpenPageAsync("/peer", cancellationToken: ct);

                UIClientCommandResult signIn = await page1.Component("signin-large-btn").ClickAsync(ct);
                Assert.True(signIn.Succeeded);

                await page1.FlushAsync(ct);
                await page2.FlushAsync(ct);

                Assert.DoesNotContain(HttpStatusCode.Unauthorized, intercept.ObservedStatusCodes);
                Assert.StartsWith("SIGNED-IN-", page1.Component("payload-text").Title, StringComparison.Ordinal);
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    [Fact]
    public async Task UnhandledPushStagingFaultIsRecordedAndSurfacedByFlushAsync()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<BatchTwoWebStartup, BatchTwoUIStartup>();
        try
        {
            await WebTestHostStart.StartAsync(app);
            TestServer server = app.GetTestServer();
            InterceptingHandlerState intercept = new();

            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                () => new InterceptingHandler(intercept, server.CreateHandler()),
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);
                intercept.FailValueGets = true;

                UIClientCommandResult startFault = await page.Component("push-fault-btn").ClickAsync(ct);
                Assert.True(startFault.Succeeded);

                _ = app.Services.GetRequiredService<PushFaultGate>().Release.TrySetResult();

                using CancellationTokenSource waitCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                waitCts.CancelAfter(TimeSpan.FromSeconds(8));

                HttpRequestException? caught = null;
                while (caught is null && !waitCts.IsCancellationRequested)
                {
                    try
                    {
                        await Task.Delay(20, waitCts.Token);
                        await page.FlushAsync(waitCts.Token);
                    }
                    catch (HttpRequestException ex)
                    {
                        caught = ex;
                    }
                }

                Assert.NotNull(caught);
                _ = await Assert.ThrowsAsync<HttpRequestException>(() => page.FlushAsync(ct));
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    [Fact]
    public async Task RemoteClientRoundTripsColorsValidationResponsiveLeaveDrawersExpandAndSystemNotificationWords()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<BatchTwoWebStartup, BatchTwoUIStartup>();
        try
        {
            await WebTestHostStart.StartAsync(app);
            TestServer server = app.GetTestServer();

            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                server.CreateHandler,
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                // Wire responsive UIFieldBoxAlignment resolved from compiled remote view JSON.
                Assert.Equal(UIFieldBoxAlignment.Large, page.Component("responsive-stack").Get<UIFieldBoxAlignment>(IVisualComponent.AlignWithFieldBoxesProperty));
                page.SetViewportWidth(480);
                Assert.Equal(UIFieldBoxAlignment.Small, page.Component("responsive-stack").Get<UIFieldBoxAlignment>(IVisualComponent.AlignWithFieldBoxesProperty));

                // Push live server updates for ColorVariant (explicit RGB), UIThemeColor, BadgeItem and UIValidationMessage.
                UIClientCommandResult updateVisuals = await page.Component("update-visuals-btn").ClickAsync(ct);
                Assert.True(updateVisuals.Succeeded);

                ColorVariant expectedRgb = ColorVariant.FromRgb(0x00, 0x6E, 0x64, ColorAdjustment.None, factor: 0, opacity: 200);
                ColorVariant expectedPalette = new(ColorName.AstralTeal, ColorAdjustment.Tint, 4, 240);
                UIThemeColor expectedTheme = UIThemeColor.Create(expectedPalette, expectedRgb);

                Assert.Equal(expectedTheme, page.Component("color-input").Get<UIThemeColor>(IInputComponent.ValueProperty));
                Assert.Equal(expectedPalette, page.Component("color-input").Get<ColorVariant>(IInputComponent.ValueProperty));

                Assert.Equal(expectedTheme, page.Component("badges").Row("b1").Root.Get<UIThemeColor>(BadgeComponent.ColorProperty));
                BadgeItem insertedBadge = page.Component("badges").Row("b2").ItemAs<BadgeItem>();
                Assert.Equal(expectedTheme, insertedBadge.BadgeColor);

                Assert.Equal(UIValidationSeverity.Warning, page.Component("validated-input").ValidationSeverity);
                Assert.Equal("Minimum 4 items", page.Component("validated-input").ValidationMessage);

                // Side drawer over remote transport at phone width.
                Assert.False(page.IsDrawerOpen(UISide.Left));
                UIClientCommandResult openedDrawer = await page.OpenDrawerAsync(UISide.Left, ct);
                Assert.True(openedDrawer.Succeeded);
                Assert.True(page.IsDrawerOpen(UISide.Left));
                Assert.Equal("Drawer opens: 1", page.Component("drawer-count").Title);
                page.CloseDrawer(UISide.Left);
                Assert.False(page.IsDrawerOpen(UISide.Left));

                // ExpandFieldEffect over remote transport.
                _ = await page.Component("expand-btn").ClickAsync(ct);
                Assert.Equal("remote-notes", page.ExpandedFieldId);
                page.CloseExpandedField();
                Assert.Null(page.ExpandedFieldId);

                // System notification word prefetching (Action.Title + AddressTitle) & PressNotificationActionAsync + RequestLeaveAsync.
                _ = await page.Component("dirty-btn").ClickAsync(ct);
                Assert.True(page.HoldsUnsavedWork);

                _ = await page.Component("sys-notify-btn").ClickAsync(ct);
                ShowSystemNotificationEffect sysToast = page.EffectsOf<ShowSystemNotificationEffect>()[^1];
                Assert.Equal("Open mailbox", page.Words(sysToast.AddressTitle));
                Assert.Equal("Mark read", page.Words(sysToast.Action?.Title));

                UIClientCommandResult leaveViaNotification = await page.PressNotificationActionAsync(sysToast, ct);
                ConfirmLeaveEffect confirm = Assert.IsType<ConfirmLeaveEffect>(Assert.Single(leaveViaNotification.Effects));
                Assert.Equal("/peer", confirm.Target);

                UIClientCommandResult explicitLeave = await page.RequestLeaveAsync("/peer", ct);
                ConfirmLeaveEffect explicitConfirm = Assert.IsType<ConfirmLeaveEffect>(Assert.Single(explicitLeave.Effects));
                Assert.Equal("/peer", explicitConfirm.Target);
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    private sealed class InterceptingHandlerState
    {
        public int ValueGetDelayMs { get; set; }

        public int SessionKeyDelayMs { get; set; }

        public bool FailValueGets { get; set; }

        public ConcurrentQueue<HttpStatusCode> ObservedStatusCodes { get; } = new();
    }

    private sealed class InterceptingHandler(InterceptingHandlerState state, HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;

            if (request.Method == HttpMethod.Get && path.StartsWith("/_ne/values/", StringComparison.Ordinal))
            {
                if (state.FailValueGets)
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError);

                if (state.ValueGetDelayMs > 0)
                    await Task.Delay(state.ValueGetDelayMs, cancellationToken).ConfigureAwait(false);
            }
            else if (request.Method == HttpMethod.Post && string.Equals(path, "/_ne/session/key", StringComparison.Ordinal) && state.SessionKeyDelayMs > 0)
            {
                await Task.Delay(state.SessionKeyDelayMs, cancellationToken).ConfigureAwait(false);
            }

            HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            state.ObservedStatusCodes.Enqueue(response.StatusCode);
            return response;
        }
    }

    private sealed class OnDemandTranslationSource : ITranslationSource
    {
        private readonly Dictionary<string, string> _en = new(StringComparer.Ordinal)
        {
            ["page.title"] = "Remote Batch Two",
            ["page.min_items"] = "Minimum {count} items",
            ["page.open_mailbox"] = "Open mailbox",
            ["page.mark_read"] = "Mark read"
        };

        public IReadOnlyList<string> Languages { get; } = ["en"];

        public bool TryTranslate(string language, string key, [NotNullWhen(true)] out string? value)
        {
            if (string.Equals(language, "en", StringComparison.Ordinal) && _en.TryGetValue(key, out var found))
            {
                value = found;
                return true;
            }

            value = null;
            return false;
        }
    }

    internal sealed partial class BatchTwoRemoteController : UIControllerBase
    {
        private int _drawerOpens;

        [RecursiveMember]
        public partial string Payload { get; set; } = "INITIAL";

        [RecursiveMember]
        public partial string DrawerCountText { get; set; } = "Drawer opens: 0";

        [RecursiveMember]
        public partial UIThemeColor PickedColor { get; set; } = UIThemeColor.Primary;

        [RecursiveMember]
        public partial UIValidationMessage? FieldValidation { get; set; }

        [RecursiveMember(false)]
        public RecursiveCollection<BadgeItem> Badges { get; } =
        [
            new BadgeItem { Id = "b1", IsContent = true, BadgeTitle = "State", BadgeColor = UIThemeColor.Primary }
        ];

        [UICommand]
        public void StartPushRace()
        {
            IUIHost host = Context.Services.GetRequiredService<IUIHost>();
            NE.Standard.UI.Shell.Runtime.UIHandle handle = Context.Handle;

            Context.Runtime.Start(async ct =>
            {
                await Context.Runtime.InvokeAsync(() => Payload = "LARGE-" + new string('A', 10000), ct).ConfigureAwait(false);
                _ = await host.FlushAsync(handle, ct).ConfigureAwait(false);

                await Context.Runtime.InvokeAsync(() => Payload = "FINAL-SMALL", ct).ConfigureAwait(false);
                _ = await host.FlushAsync(handle, ct).ConfigureAwait(false);
            });
        }

        [UICommand]
        public void StartFaultedPush()
        {
            IUIHost host = Context.Services.GetRequiredService<IUIHost>();
            PushFaultGate gate = Context.Services.GetRequiredService<PushFaultGate>();
            NE.Standard.UI.Shell.Runtime.UIHandle handle = Context.Handle;

            Context.Runtime.Start(async ct =>
            {
                await gate.Release.Task.WaitAsync(ct).ConfigureAwait(false);
                await Context.Runtime.InvokeAsync(() => Payload = "FAULT-" + new string('Z', WebOutgoingValues.LargeValueBytes), ct).ConfigureAwait(false);
                _ = await host.FlushAsync(handle, ct).ConfigureAwait(false);
            });
        }

        [UICommand]
        public async Task SignInAndStageLargeAsync(CancellationToken cancellationToken)
        {
            await Context.SignInAsync("user-99", new HashSet<string> { "admin" }, new HashSet<string>(), cancellationToken).ConfigureAwait(false);
            Payload = "SIGNED-IN-" + new string('S', WebOutgoingValues.LargeValueBytes);
        }

        [UICommand]
        public void UpdateVisuals()
        {
            ColorVariant rgb = ColorVariant.FromRgb(0x00, 0x6E, 0x64, ColorAdjustment.None, factor: 0, opacity: 200);
            ColorVariant palette = new(ColorName.AstralTeal, ColorAdjustment.Tint, 4, 240);
            UIThemeColor dual = UIThemeColor.Create(palette, rgb);

            PickedColor = dual;
            Badges[0].BadgeColor = dual;
            Badges.Add(new BadgeItem { Id = "b2", IsContent = true, BadgeTitle = "Dual", BadgeColor = dual });
            FieldValidation = new UIValidationMessage(UIValidationSeverity.Warning, UIPhrase.Of("page.min_items", ("count", 4)));
        }

        [UICommand]
        public void OnDrawerOpened()
        {
            _drawerOpens++;
            DrawerCountText = $"Drawer opens: {_drawerOpens}";
        }

        [UICommand]
        public static UICommandResult ExpandNotes()
            => UICommandResult.Ok([new ExpandFieldEffect("remote-notes")]);

        [UICommand]
        public void MarkDirty()
            => HoldsUnsavedWork = true;

        [UICommand]
        public static UICommandResult SendSystemNotification()
            => UICommandResult.Ok([
                new ShowSystemNotificationEffect(new UIPhrase("page.title"))
                {
                    Address = "/peer",
                    AddressTitle = new UIPhrase("page.open_mailbox"),
                    Action = new UINotificationAction(new UIPhrase("page.mark_read"), nameof(AckSystemNotification))
                }
            ]);

        [UICommand]
        public void AckSystemNotification()
            => HoldsUnsavedWork = false;
    }

    internal sealed class BatchTwoRemoteView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.remote.batch-two";

        protected override IVisualComponent? CreateLeftSide()
            => new ContainerComponent("remote-left")
                .OnDrawerOpen(nameof(BatchTwoRemoteController.OnDrawerOpened))
                .AddChild(new TextComponent().SetTitle("Side"));

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("payload-text").BindTitle<BatchTwoRemoteController>(static x => x.Payload).AsContent(ITextBaseComponent.TitleProperty))
                .AddChild(new TextComponent("drawer-count").BindTitle<BatchTwoRemoteController>(static x => x.DrawerCountText).AsContent(ITextBaseComponent.TitleProperty))
                .AddChild(new ColorInputComponent("color-input").SetTitle("Color").BindValue<BatchTwoRemoteController>(static x => x.PickedColor))
                .AddChild(new TextInputComponent("validated-input").SetTitle("Validated").BindValidation<BatchTwoRemoteController>(static x => x.FieldValidation))
                .AddChild(new StackPanelComponent("responsive-stack")
                    .SetAlignWithFieldBoxes(UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.Small, md: UIFieldBoxAlignment.Large))
                )
                .AddChild(new ItemsViewComponent("badges")
                    .BindItems<BatchTwoRemoteController>(static x => x.Badges)
                    .SetTemplate(new BadgeComponent().BindTitle(nameof(BadgeItem.BadgeTitle), UIBindingScope.Relative).BindColor(nameof(BadgeItem.BadgeColor), UIBindingScope.Relative))
                )
                .AddChild(new TextAreaComponent("remote-notes").SetTitle("Notes").SetExpandable())
                .AddChild(new ButtonComponent("push-race-btn").SetTitle("Race").OnClick(nameof(BatchTwoRemoteController.StartPushRace)))
                .AddChild(new ButtonComponent("push-fault-btn").SetTitle("Fault").OnClick(nameof(BatchTwoRemoteController.StartFaultedPush)))
                .AddChild(new ButtonComponent("signin-large-btn").SetTitle("SignInLarge").OnClick(nameof(BatchTwoRemoteController.SignInAndStageLargeAsync)))
                .AddChild(new ButtonComponent("update-visuals-btn").SetTitle("Visuals").OnClick(nameof(BatchTwoRemoteController.UpdateVisuals)))
                .AddChild(new ButtonComponent("expand-btn").SetTitle("Expand").OnClick(nameof(BatchTwoRemoteController.ExpandNotes)))
                .AddChild(new ButtonComponent("dirty-btn").SetTitle("Dirty").OnClick(nameof(BatchTwoRemoteController.MarkDirty)))
                .AddChild(new ButtonComponent("sys-notify-btn").SetTitle("Notify").OnClick(nameof(BatchTwoRemoteController.SendSystemNotification)));
    }

    internal sealed class PeerRemoteView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.remote.batch-two-peer";

        protected override IVisualComponent CreateContent()
            => new TextComponent("peer-label").SetTitle("Peer").AsContent(ITextBaseComponent.TitleProperty);
    }

    private sealed class BatchTwoUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application
                .Route<BatchTwoRemoteView, BatchTwoRemoteController>("/")
                .Route<PeerRemoteView, BatchTwoRemoteController>("/peer")
                .AddLocalizationSource(new OnDemandTranslationSource());
    }

    private sealed class PushFaultGate
    {
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class BatchTwoWebStartup : WebStartupBase<BatchTwoUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services
                .AddSingleton<PushFaultGate>()
                .AddStandardRenderers()
                .Configure<WebEndpointOptions>(static options => options.EnableClientViewEndpoint = true);
    }
}
