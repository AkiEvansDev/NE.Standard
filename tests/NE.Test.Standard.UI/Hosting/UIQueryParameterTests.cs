using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// Verifies declarative <see cref="UIQueryParameterAttribute"/> controller bindings and <see cref="IAddressKeyComponent"/> tab strips:
/// initial query hydration, post-<c>OnInitializeAsync</c> default omission, <c>OnNavigatedAsync</c> clamping, two-way client synchronization,
/// history navigation, and compile/route collision validation.
/// </summary>
public sealed partial class UIQueryParameterTests
{
    private const string CatalogueRoute = "/catalogue";
    private const string TabsRoute = "/tabs-address";
    private const string StaticTabsRoute = "/static-tabs";

    [Fact]
    public async Task InitialOpenHydratesQueryParametersBeforeOnNavigatedAndClampsReflectedAddress()
    {
        await using UITestApp app = CreateApp();
        Guid correlation = Guid.Parse("24682468-2468-2468-2468-246824682468");

        UITestPage page = await app.OpenAsync(
            $"{CatalogueRoute}?tenant=acme&q=chair&page=0&active=false&sort=PriceDesc&correlation={correlation:D}&since=2026-04-02&limit=20&tag=wood&tag=oak&list=one&list=two&utm=mail",
            cancellationToken: TestContext.Current.CancellationToken
        );

        CatalogueQueryController controller = page.Controller<CatalogueQueryController>();

        Assert.Equal("chair", controller.SearchQuery);
        Assert.Equal(1, controller.SeenClampedFromZero);
        Assert.Equal(2, controller.Page);
        Assert.False(controller.Active);
        Assert.Equal(CatalogueSort.PriceDesc, controller.Sort);
        Assert.Equal(correlation, controller.CorrelationId);
        Assert.Equal(new DateOnly(2026, 4, 2), controller.Since);
        Assert.Equal(20, controller.Limit);
        Assert.Equal(["wood", "oak"], controller.Tags);
        Assert.Equal(["one", "two"], controller.List);

        // Page was clamped from 0 to 2 in OnNavigatedAsync (default is 2 from OnInitializeAsync, so `page` is omitted from the clean URL!),
        // while `tenant` (IdentityParameter) and `utm` (unmanaged query parameter) stay intact.
        UINavigationRequest nav = page.Navigation;
        Assert.False(nav.TryGetParameter("page", out _));
        Assert.True(nav.TryGetParameter("tenant", out var tenant) && tenant == "acme");
        Assert.True(nav.TryGetParameter("utm", out var utm) && utm == "mail");
        Assert.True(nav.TryGetParameter("q", out var q) && q == "chair");
        Assert.True(nav.TryGetParameter("active", out var active) && active == "false");
        Assert.True(nav.TryGetParameter("sort", out var sort) && sort == "PriceDesc");
        Assert.Contains("tag=wood&tag=oak", page.Address, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RepeatedScalarQueryParametersBindFirstValueMatchingTryGetParameter()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(
            $"{CatalogueRoute}?tenant=acme&q=desk&q=sofa&page=3&page=9&tag=wood&tag=oak",
            cancellationToken: TestContext.Current.CancellationToken
        );

        CatalogueQueryController controller = page.Controller<CatalogueQueryController>();

        Assert.Equal("desk", controller.SearchQuery);
        Assert.Equal(3, controller.Page);
        Assert.Equal(["wood", "oak"], controller.Tags);
        Assert.True(page.Navigation.TryGetParameter("q", out var navQuery) && navQuery == "desk");
        Assert.True(page.Navigation.TryGetParameter<int>("page", out var navPage) && navPage == 3);
    }

    [Fact]
    public async Task CleanInitialLoadEmitsNoPageUpdateAndKeepsCleanAddress()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddTransient(_ => new CatalogueQueryController()),
            configureApplication: application => _ = application.Route<CatalogueQueryView, CatalogueQueryController>(CatalogueRoute, route => route.Identity("tenant"))
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, CatalogueRoute, "tab-1");
        ServerChangeSet initial = await resolution.Runtime!.BuildInitialChangeSetAsync([], TestContext.Current.CancellationToken);

        Assert.Empty(initial.Updates.OfType<ServerPageUIUpdate>());
    }

    [Fact]
    public async Task ControllerWritesAndTwoWayInputsMergeIntoAddressAndOmitDefaults()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync($"{CatalogueRoute}?tenant=acme&utm=keep", cancellationToken: TestContext.Current.CancellationToken);

        // Initial defaults after OnInitializeAsync: SearchQuery = "", Page = 2, Active = true, Sort = Relevance.
        Assert.Equal($"{CatalogueRoute}?tenant=acme&utm=keep", page.Address);

        _ = await page.Component("search").SetValueAsync("desk", TestContext.Current.CancellationToken);
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.True(page.Navigation.TryGetParameter("q", out var queryAfterType) && queryAfterType == "desk");
        Assert.True(page.Navigation.TryGetParameter("tenant", out var tenantAfterType) && tenantAfterType == "acme");
        Assert.True(page.Navigation.TryGetParameter("utm", out var utmAfterType) && utmAfterType == "keep");

        _ = await page.Component("next-page").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(page.Navigation.TryGetParameter("page", out var pageThree) && pageThree == "3");

        // Returning SearchQuery and Page to their post-OnInitializeAsync defaults ("", 2) removes `q` and `page` from the URL.
        _ = await page.Component("reset-filters").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal($"{CatalogueRoute}?tenant=acme&utm=keep", page.Address);
    }

    [Fact]
    public async Task SameRouteHistoryNavigationRestoresPostInitializeDefaultsWhenParametersAreAbsent()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync($"{CatalogueRoute}?tenant=acme", cancellationToken: TestContext.Current.CancellationToken);
        CatalogueQueryController controller = page.Controller<CatalogueQueryController>();

        Assert.Equal(2, controller.Page);
        Assert.Equal(string.Empty, controller.SearchQuery);

        _ = await page.Component("push-filtered").ClickAsync(TestContext.Current.CancellationToken);
        _ = await page.GoBackAsync(TestContext.Current.CancellationToken);

        //Wait: PushAddressEffect changed the client history from `?tenant=acme` to `?tenant=acme&q=lamp&page=4`, then GoBackAsync stepped back to `?tenant=acme`.
        Assert.Equal($"{CatalogueRoute}?tenant=acme", page.Address);
        Assert.Equal(2, controller.Page);
        Assert.Equal(string.Empty, controller.SearchQuery);

        _ = await page.GoForwardAsync(TestContext.Current.CancellationToken);
        Assert.Equal("lamp", controller.SearchQuery);
        Assert.Equal(4, controller.Page);
    }

    [Fact]
    public async Task TabsAndTabsViewAddressKeysSyncInitialSelectionClicksDefaultsAndHistory()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync($"{TabsRoute}?section=logs&box=sent&keep=1", cancellationToken: TestContext.Current.CancellationToken);
        TabsAddressController controller = page.Controller<TabsAddressController>();

        // `section` has authored default `SetSelectedKey("metrics")`; `box` is bound TwoWay to `Controller.SelectedBox` (default first item "inbox").
        Assert.Equal("logs", page.Component("main-tabs").Get(ISelectedKeyComponent.SelectedKeyProperty));
        Assert.Equal("sent", page.Component("mail-tabs").Get(ISelectedKeyComponent.SelectedKeyProperty));
        Assert.Equal("sent", controller.SelectedBox);

        // Clicking the authored default tab ("metrics") on `main-tabs` removes `section` while keeping `box=sent` and `keep=1`.
        _ = await page.Component("cap-metrics").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("metrics", page.Component("main-tabs").Get(ISelectedKeyComponent.SelectedKeyProperty));
        Assert.False(page.Navigation.TryGetParameter("section", out _));
        Assert.True(page.Navigation.TryGetParameter("box", out var stillSent) && stillSent == "sent");
        Assert.True(page.Navigation.TryGetParameter("keep", out var stillKeep) && stillKeep == "1");

        // Choosing the first tab ("inbox") on `mail-tabs` removes `box` too and updates the bound controller property.
        _ = await page.Component("mail-tabs").Row("inbox").ChooseAsync(TestContext.Current.CancellationToken);
        await page.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal("inbox", controller.SelectedBox);
        Assert.Equal($"{TabsRoute}?keep=1", page.Address);

        // Controller pushing `SelectedBox = "archive"` updates the URL to include `box=archive`.
        _ = await page.Component("select-archive").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(page.Navigation.TryGetParameter("box", out var archive) && archive == "archive");

        // Push a new history entry, then NavigateBackEffect restores both strips from the previous history entry!
        _ = await page.Component("push-overview-History").ClickAsync(TestContext.Current.CancellationToken);
        _ = await page.Component("go-back-effect").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("metrics", page.Component("main-tabs").Get(ISelectedKeyComponent.SelectedKeyProperty));
        Assert.Equal("archive", page.Component("mail-tabs").Get(ISelectedKeyComponent.SelectedKeyProperty));
    }

    [Fact]
    public async Task ControllerlessRouteSupportsTabsAddressKeyAndHistoryStepping()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync($"{StaticTabsRoute}?tab=second", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("second", page.Component("static-tabs").Get(ISelectedKeyComponent.SelectedKeyProperty));

        _ = await page.Component("static-first").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal(StaticTabsRoute, page.Address);

        _ = await page.Component("static-second").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal($"{StaticTabsRoute}?tab=second", page.Address);
    }

    [Fact]
    public void InvalidControllerQueryParameterDeclarationsAreRefused()
    {
        InvalidOperationException missingRecursive = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<EmptyView, MissingRecursiveQueryController>("/bad")));
        Assert.Contains("RecursiveMember", missingRecursive.Message, StringComparison.Ordinal);

        InvalidOperationException getterOnly = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<EmptyView, GetterOnlyQueryController>("/bad")));
        Assert.Contains("getter and a non-init setter", getterOnly.Message, StringComparison.Ordinal);

        InvalidOperationException unsupportedType = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<EmptyView, UnsupportedTypeQueryController>("/bad")));
        Assert.Contains("unsupported [UIQueryParameter] type", unsupportedType.Message, StringComparison.Ordinal);

        InvalidOperationException duplicateKey = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<EmptyView, DuplicateKeyQueryController>("/bad")));
        Assert.Contains("binds query parameter", duplicateKey.Message, StringComparison.Ordinal);

        InvalidOperationException identityCollision = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<EmptyView, CatalogueQueryController>("/bad", route => route.Identity("q"))));
        Assert.Contains("keys its runtimes by", identityCollision.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvalidTabsAddressKeysAreRefusedAtCompileAndRouteSetup()
    {
        InvalidOperationException blankKey = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<BlankAddressKeyView>("/bad")));
        Assert.Contains("non-empty query parameter name", blankKey.Message, StringComparison.Ordinal);

        InvalidOperationException insideTemplate = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<TemplatedAddressKeyView>("/bad")));
        Assert.Contains("inside an item template", insideTemplate.Message, StringComparison.Ordinal);

        InvalidOperationException duplicateInView = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<DuplicateAddressKeyView>("/bad")));
        Assert.Contains("both claim query parameter", duplicateInView.Message, StringComparison.Ordinal);

        InvalidOperationException collidesWithQueryParam = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<CollidingWithControllerQueryView, CatalogueQueryController>("/bad")));
        Assert.Contains("UIQueryParameter", collidesWithQueryParam.Message, StringComparison.Ordinal);

        InvalidOperationException collidesWithIdentity = Assert.Throws<InvalidOperationException>(() => BuildApp(app => app.Route<StaticTabsAddressView, EmptyController>("/bad", route => route.Identity("tab"))));
        Assert.Contains("keys its runtimes by", collidesWithIdentity.Message, StringComparison.Ordinal);

        // Under Lazy compilation mode, startup defers compiling the view, and the first GetView() refuses the Identity collision via InspectRouteView.
        using UITestHost lazyHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddTransient(_ => new EmptyController()),
            configureApplication: app => _ = app.Route<StaticTabsAddressView, EmptyController>("/bad", route => route.Identity("tab").CompilationMode(UIViewCompilationMode.Lazy))
        );
        UIRouteEntry lazyEntry = lazyHost.Application.Routes.GetRequiredEntry("/bad");
        InvalidOperationException lazyIdentityCollision = Assert.Throws<InvalidOperationException>(lazyEntry.GetView);
        Assert.Contains("keys its runtimes by", lazyIdentityCollision.Message, StringComparison.Ordinal);

        RuntimeResolution diverted = await UITestHostFactory.AttachRuntimeAsync(lazyHost.Host, "/bad", "tab-1");
        Assert.Equal("/error", diverted.ViewResolution.Navigation.Route);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            configureServices: services =>
            {
                _ = services.AddTransient(_ => new CatalogueQueryController());
                _ = services.AddTransient(_ => new TabsAddressController());
            },
            configureApplication: application =>
            {
                _ = application.Route<CatalogueQueryView, CatalogueQueryController>(CatalogueRoute, route => route.Identity("tenant"));
                _ = application.Route<TabsAddressView, TabsAddressController>(TabsRoute);
                _ = application.Route<StaticTabsAddressView>(StaticTabsRoute);
            }
        );

    private static void BuildApp(Action<UIApplicationBuilder> configure)
    {
        using UITestHost _ = UITestHostFactory.Create(configureApplication: configure);
    }

    internal enum CatalogueSort
    {
        Relevance,
        PriceAsc,
        PriceDesc
    }

    internal sealed class CatalogueQueryView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.query-params.catalogue";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextInputComponent("search").BindValue(nameof(CatalogueQueryController.SearchQuery)))
                .AddChild(new ButtonComponent("next-page").OnClick(nameof(CatalogueQueryController.NextPage)))
                .AddChild(new ButtonComponent("reset-filters").OnClick(nameof(CatalogueQueryController.ResetFilters)))
                .AddChild(new ButtonComponent("push-filtered").OnClick(nameof(CatalogueQueryController.PushFiltered)));
    }

    internal sealed partial class CatalogueQueryController : UIControllerBase
    {
        public int SeenClampedFromZero { get; private set; }

        [UIQueryParameter("q")]
        [RecursiveMember]
        public partial string SearchQuery { get; set; } = string.Empty;

        [UIQueryParameter]
        [RecursiveMember]
        public partial int Page { get; set; } = 1;

        [UIQueryParameter]
        [RecursiveMember]
        public partial bool Active { get; set; } = true;

        [UIQueryParameter]
        [RecursiveMember]
        public partial CatalogueSort Sort { get; set; } = CatalogueSort.Relevance;

        [UIQueryParameter("correlation")]
        [RecursiveMember]
        public partial Guid? CorrelationId { get; set; }

        [UIQueryParameter]
        [RecursiveMember]
        public partial DateOnly? Since { get; set; }

        [UIQueryParameter]
        [RecursiveMember]
        public partial int? Limit { get; set; }

        [UIQueryParameter("tag")]
        [RecursiveMember]
        public partial string[] Tags { get; set; } = [];

        [UIQueryParameter]
        [RecursiveMember]
        public partial IReadOnlyList<string> List { get; set; } = [];

        protected override Task OnInitializeAsync(CancellationToken cancellationToken)
        {
            // Post-OnInitializeAsync default is Page = 2!
            Page = 2;
            return Task.CompletedTask;
        }

        protected override Task OnNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
        {
            if (Page < 1)
            {
                SeenClampedFromZero++;
                Page = 2;
            }

            return Task.CompletedTask;
        }

        [UICommand]
        public void NextPage()
            => Page++;

        [UICommand]
        public void ResetFilters()
        {
            SearchQuery = string.Empty;
            Page = 2;
        }

        [UICommand]
        public static UICommandResult PushFiltered()
            => UICommandResult.Ok([
                new PushAddressEffect(new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["tenant"] = "acme",
                    ["q"] = "lamp",
                    ["page"] = "4"
                })
            ]);
    }

    internal sealed class TabsAddressView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.query-params.tabs";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TabsComponent("main-tabs")
                    .SetAddressKey("section")
                    .SetSelectedKey("metrics")
                    .AddTab("overview", new TabCaptionComponent("cap-overview").SetTitle("Overview"), new TextComponent().SetTitle("Overview Page"))
                    .AddTab("metrics", new TabCaptionComponent("cap-metrics").SetTitle("Metrics"), new TextComponent().SetTitle("Metrics Page"))
                    .AddTab("logs", new TabCaptionComponent("cap-logs").SetTitle("Logs"), new TextComponent().SetTitle("Logs Page"))
                )
                .AddChild(new TabsViewComponent("mail-tabs")
                    .SetAddressKey("box")
                    .BindItems(nameof(TabsAddressController.Boxes))
                    .BindSelectedKey(nameof(TabsAddressController.SelectedBox))
                )
                .AddChild(new ButtonComponent("select-archive").OnClick(nameof(TabsAddressController.SelectArchive)))
                .AddChild(new ButtonComponent("push-overview-History").OnClick(nameof(TabsAddressController.PushOverviewHistory)))
                .AddChild(new ButtonComponent("go-back-effect").OnClick(nameof(TabsAddressController.StepBack)));
    }

    internal sealed partial class TabsAddressController : UIControllerBase
    {
        [RecursiveMember(false)]
        public RecursiveCollection<TabItem> Boxes { get; } =
        [
            new TabItem { Id = "inbox", Title = "Inbox" },
            new TabItem { Id = "sent", Title = "Sent" },
            new TabItem { Id = "archive", Title = "Archive" }
        ];

        [RecursiveMember]
        public partial string SelectedBox { get; set; } = "inbox";

        [UICommand]
        public void SelectArchive()
            => SelectedBox = "archive";

        [UICommand]
        public static UICommandResult PushOverviewHistory()
            => UICommandResult.Ok([
                new PushAddressEffect(new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["keep"] = "1",
                    ["section"] = "overview",
                    ["box"] = "sent"
                })
            ]);

        [UICommand]
        public static UICommandResult StepBack()
            => UICommandResult.Ok([new NavigateBackEffect(TabsRoute)]);
    }

    internal sealed class StaticTabsAddressView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.query-params.static-tabs";

        protected override IVisualComponent CreateContent()
            => new TabsComponent("static-tabs")
                .SetAddressKey("tab")
                .AddTab("first", new TabCaptionComponent("static-first").SetTitle("First"), new TextComponent().SetTitle("First Page"))
                .AddTab("second", new TabCaptionComponent("static-second").SetTitle("Second"), new TextComponent().SetTitle("Second Page"));
    }

    internal sealed class EmptyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.query-params.empty";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent();
    }

    internal sealed class EmptyController : UIControllerBase;

    internal sealed partial class MissingRecursiveQueryController : UIControllerBase
    {
        [UIQueryParameter]
        [RecursiveMember(false)]
        public string Filter { get; set; } = string.Empty;
    }

    internal sealed partial class GetterOnlyQueryController : UIControllerBase
    {
        [UIQueryParameter]
        public string Filter { get; } = string.Empty;
    }

    internal sealed partial class UnsupportedTypeQueryController : UIControllerBase
    {
        [UIQueryParameter]
        [RecursiveMember]
        public partial Uri? Endpoint { get; set; }
    }

    internal sealed partial class DuplicateKeyQueryController : UIControllerBase
    {
        [UIQueryParameter("q")]
        [RecursiveMember]
        public partial string First { get; set; } = string.Empty;

        [UIQueryParameter("q")]
        [RecursiveMember]
        public partial string Second { get; set; } = string.Empty;
    }

    internal sealed class BlankAddressKeyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.query-params.blank-address-key";

        protected override IVisualComponent CreateContent()
            => new TabsComponent().SetAddressKey("   ").AddTab("a", "A", new ContainerComponent());
    }

    internal sealed class TemplatedAddressKeyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.query-params.templated-address-key";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent()
                .SetItems([new TextItem { Id = "1", Title = "Row" }])
                .SetTemplate(new TabsComponent().SetAddressKey("tab").AddTab("a", "A", new ContainerComponent()));
    }

    internal sealed class DuplicateAddressKeyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.query-params.duplicate-address-key";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TabsComponent().SetAddressKey("tab").AddTab("a", "A", new ContainerComponent()))
                .AddChild(new TabsViewComponent().SetAddressKey("tab").SetItems([new TabItem { Id = "x", Title = "X" }]));
    }

    internal sealed class CollidingWithControllerQueryView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.query-params.colliding-address-key";

        protected override IVisualComponent CreateContent()
            => new TabsComponent().SetAddressKey("q").AddTab("a", "A", new ContainerComponent());
    }
}
