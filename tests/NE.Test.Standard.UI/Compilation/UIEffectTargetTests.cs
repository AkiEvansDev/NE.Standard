using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// An effect is held to what its target is, not to its type key: a component derived from a tree renames its nodes; text goes into a
/// text input or a text area alone; a command's insert of the pressed row's key, which no press answers, is dropped.
/// </summary>
public sealed class UIEffectTargetTests
{
    private const string Route = "/effect-targets";

    [Fact]
    public void AComponentDerivedFromATreeTakesARename()
        => Assert.NotNull(Compile(new ContainerComponent()
            .AddChild(new UITestFolderTree("folders"))
            .AddChild(new ButtonComponent("rename").InteractOn(EventNames.Click, new RenameItemEffect("folders", "n1")))
        ));

    [Fact]
    public void EveryHostThatRenamesItsItemsTakesOneRename()
        => Assert.NotNull(Compile(new ContainerComponent()
            .AddChild(new TabsViewComponent("editor"))
            .AddChild(new ButtonComponent("rename").InteractOn(EventNames.Click, new RenameItemEffect("editor", "readme")))
        ));

    [Fact]
    public void EveryTextComponentAndHeaderRegionTakesInlineRenameAndRaisesRename()
    {
        ExpanderHeaderRegion? expanderHeader = null;
        CardHeaderRegion? cardHeader = null;

        Assert.NotNull(Compile(new ContainerComponent()
            .AddChild(new ExpanderComponent("section")
                .ConfigureDefaultHeader(header =>
                {
                    expanderHeader = header;
                    _ = header
                        .SetRenamable(true)
                        .BindRenamedTitle(nameof(UITestEffectTargetController.SectionTitle))
                        .OnRename(nameof(UITestEffectTargetController.Renamed));
                })
            )
            .AddChild(new CardComponent("card")
                .ConfigureDefaultHeader(header =>
                {
                    cardHeader = header;
                    _ = header
                        .SetRenamable(true)
                        .BindRenamedTitle(nameof(UITestEffectTargetController.SectionTitle))
                        .OnRename(nameof(UITestEffectTargetController.Renamed));
                })
            )
            .AddChild(new ButtonComponent("rename-section").InteractOn(EventNames.Click, new RenameItemEffect(expanderHeader!)))
            .AddChild(new ButtonComponent("rename-card").InteractOn(EventNames.Click, new RenameItemEffect(cardHeader!)))
        ));
    }

    [Fact]
    public void InlineRenameWithoutAWritableRenamedTitleBindingIsRefused()
    {
        InvalidOperationException unrenamableText = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextComponent("heading")
                .BindTitle(nameof(UITestEffectTargetController.SectionTitle))
                .SetRenamable(true)
            )
        ));
        Assert.Contains("RenamedTitle", unrenamableText.Message, StringComparison.Ordinal);

        InvalidOperationException oneWayRenamedTitle = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextComponent("heading")
                .BindTitle(nameof(UITestEffectTargetController.SectionTitle))
                .SetRenamable(true)
                .BindRenamedTitle(nameof(UITestEffectTargetController.SectionTitle), mode: UIBindingMode.OneWay)
            )
        ));
        Assert.Contains("RenamedTitle", oneWayRenamedTitle.Message, StringComparison.Ordinal);

        InvalidOperationException effectTargeted = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextComponent("heading").BindTitle(nameof(UITestEffectTargetController.SectionTitle)))
            .AddChild(new ButtonComponent("edit").InteractOn(EventNames.Click, new RenameItemEffect("heading")))
        ));
        Assert.Contains("RenamedTitle", effectTargeted.Message, StringComparison.Ordinal);

        InvalidOperationException expanderHeader = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new ExpanderComponent("section").ConfigureDefaultHeader(header => _ = header.SetRenamable(true)))
        ));
        Assert.Contains("RenamedTitle", expanderHeader.Message, StringComparison.Ordinal);

        InvalidOperationException cardHeader = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new CardComponent("card").ConfigureDefaultHeader(header => _ = header.SetRenamable(true)))
        ));
        Assert.Contains("RenamedTitle", cardHeader.Message, StringComparison.Ordinal);

        InvalidOperationException tabCaptionRegion = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TabsViewComponent("tabs-region")
                .BindItems(nameof(UITestEffectTargetController.Photos))
                .SetTemplate(new TabItemComponent().ConfigureDefaultCaption(static caption => _ = caption.SetRenamable(true)))
            )
        ));
        Assert.Contains("RenamedTitle", tabCaptionRegion.Message, StringComparison.Ordinal);

        InvalidOperationException defaultTextTemplate = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new ItemsViewComponent("rows")
                .BindItems(nameof(UITestEffectTargetController.Photos))
                .SetTemplate(new DefaultTextTemplate(binds: true).SetRenamable(true))
            )
        ));
        Assert.Contains("RenamedTitle", defaultTextTemplate.Message, StringComparison.Ordinal);

        Assert.NotNull(Compile(new ContainerComponent()
            .AddChild(new TabsViewComponent("bound-menu-tabs")
                .BindItems(nameof(UITestEffectTargetController.Photos))
                .SetTemplate(new TabItemComponent())
                .Bind(TabsViewComponent.TabMenuEntriesProperty, nameof(UITestEffectTargetController.MenuEntries))
            )
        ));
    }

    [Fact]
    public void AHostWhoseItemsDoNotRenameRefusesARename()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new ItemsViewComponent("feed"))
            .AddChild(new ButtonComponent("rename").InteractOn(EventNames.Click, new RenameItemEffect("feed", "m1")))
        ));

        Assert.Contains("'feed'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnInsertIsHeldToAFieldTheReaderTypesInto()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextComponent("title"))
            .AddChild(new ButtonComponent("emoji").InteractOn(EventNames.Click, InsertTextEffect.Literal("title", ":)")))
        ));

        Assert.Contains("'title'", refused.Message, StringComparison.Ordinal);
        Assert.NotNull(Compile(new ContainerComponent()
            .AddChild(new TextAreaComponent("composer"))
            .AddChild(new ButtonComponent("emoji").InteractOn(EventNames.Click, InsertTextEffect.Literal("composer", ":)")))
        ));
        Assert.NotNull(Compile(new ContainerComponent()
            .AddChild(new NumberInputComponent("amount"))
            .AddChild(new ButtonComponent("hundred").InteractOn(EventNames.Click, InsertTextEffect.Literal("amount", "100")))
        ));
    }

    [Fact]
    public void AnExpandFieldEffectIsHeldToAnExpandableInput()
    {
        InvalidOperationException text = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextComponent("title"))
            .AddChild(new ButtonComponent("expand").InteractOn(EventNames.Click, new ExpandFieldEffect("title")))
        ));
        InvalidOperationException singleLine = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextInputComponent("recipient"))
            .AddChild(new ButtonComponent("expand").InteractOn(EventNames.Click, new ExpandFieldEffect("recipient")))
        ));

        Assert.Contains("'title'", text.Message, StringComparison.Ordinal);
        Assert.Contains("'recipient'", singleLine.Message, StringComparison.Ordinal);
        Assert.NotNull(Compile(new ContainerComponent()
            .AddChild(new TextAreaComponent("composer"))
            .AddChild(new ButtonComponent("expand").InteractOn(EventNames.Click, new ExpandFieldEffect("composer")))
        ));
    }

    /// <summary>The runtime reads what a type key takes: two types under one key that take other effects could not be told apart.</summary>
    [Fact]
    public void TwoTypesUnderOneKeyThatTakeOtherEffectsAreRefused()
    {
        UIEffectTargets.Learn(new UITestTwinTree());
        UIEffectTargets.Learn(new UITestTwinTree());

        _ = Assert.Throws<InvalidOperationException>(() => UIEffectTargets.Learn(new UITestTwinField()));
    }

    [Fact]
    public async Task ACommandsInsertAtNoTextFieldOrOfThePressedRowsKeyIsDropped()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestEffectTargetController()),
            application => application.Route<UITestEffectTargetView, UITestEffectTargetController>(Route)
        );
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientCommandResult insert = await page.Component("insert").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(insert.Succeeded);
        Assert.Equal([ClientEffectKinds.InsertText], insert.Effects.Select(static effect => effect.Kind));
    }

    /// <summary>A row's picture named by fewer keys than its row's would be read off the first row: dropped, as the page could not tell.</summary>
    [Fact]
    public async Task ACommandsPictureInARowNamedWithoutItsRowIsDropped()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestEffectTargetController()),
            application => application.Route<UITestEffectTargetView, UITestEffectTargetController>(Route)
        );
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientCommandResult show = await page.Component("show").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(show.Succeeded);
        Assert.Equal([ClientEffectKinds.ShowImage], show.Effects.Select(static effect => effect.Kind));
    }

    private static CompiledView Compile(IVisualComponent content)
        => UIViewCompiler.Compile(new UITestEffectTargetContentView(content), typeof(UITestEffectTargetController));
}

internal sealed class UITestFolderTree(string? id = null) : TreeComponent<UITestFolderTree>(id), IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.folder-tree";
}

internal sealed class UITestTwinTree(string? id = null) : TreeComponent<UITestTwinTree>(id), IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.effect-targets.twin";
}

internal sealed class UITestTwinField(string? id = null) : TextInputComponent<UITestTwinField>(id), IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.effect-targets.twin";
}

internal sealed class UITestEffectTargetContentView(IVisualComponent content) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.effect-targets.content";

    protected override IVisualComponent CreateContent()
        => content;
}

internal sealed class UITestEffectTargetView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.effect-targets";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent("title").SetTitle("Notes"))
            .AddChild(new TextInputComponent("note"))
            .AddChild(new ButtonComponent("insert").OnClick(nameof(UITestEffectTargetController.Insert)))
            .AddChild(new ItemsViewComponent("gallery")
                .BindItems(nameof(UITestEffectTargetController.Photos))
                .SetTemplate(new ImageComponent("photo").SetSource("/photo.jpg"))
            )
            .AddChild(new ButtonComponent("show").OnClick(nameof(UITestEffectTargetController.Show)));
}

internal sealed partial class UITestEffectTargetController : UIControllerBase
{
    [RecursiveMember]
    public partial string SectionTitle { get; set; } = "Overview";

    [RecursiveMember]
    public partial UITabMenuEntries MenuEntries { get; set; } = UITabMenuEntries.Pin;

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> Photos { get; } = [new("p1", "First"), new("p2", "Second")];

    [UICommand]
    internal static UICommandResult Renamed()
        => UICommandResult.Ok();

    [UICommand]
    internal static UICommandResult Show()
        => UICommandResult.Ok([ShowImageEffect.Of("photo"), ShowImageEffect.Of("photo", "p2")]);

    [UICommand]
    internal static UICommandResult Insert()
        => UICommandResult.Ok([InsertTextEffect.Literal("title", "x"), InsertTextEffect.CurrentItemKey("note"), InsertTextEffect.Literal("note", "x")]);
}
