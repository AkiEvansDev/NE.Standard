using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Items;

/// <summary>
/// A row's own effect (<c>OnItemClick(key, effect)</c> and its siblings): one entry's press runs an effect on the page in place of the
/// command the entries' template runs for every other entry — a context menu's Copy in a message's row, a split button's entry — for
/// declared entries and bound ones alike, since the key is the item's.
/// </summary>
public sealed class UIRowEffectTests
{
    private const string Route = "/row-effects";

    [Fact]
    public void AnEntrysEffectCompilesBesideTheEntriesCommandForItsKeyAlone()
    {
        CompiledView view = Compile(new SplitButtonComponent("split")
            .AddItem(new MenuItem { Id = "copy", Title = "Copy" })
            .AddItem(new MenuItem { Id = "delete", Title = "Delete" })
            .OnItemClickWithItemKey(nameof(UITestRowEffectController.Act))
            .OnItemClick("copy", CopyToClipboardEffect.Literal("text"))
        );

        // Every entry template (a plain entry, a checkable one, a submenu's) carries it, so the key's entry runs it whatever it is drawn with.
        CompiledUIInteraction[] interactions = [.. view.Interactions.All.Where(static candidate => candidate.RowKey is not null)];

        Assert.NotEmpty(interactions);
        Assert.All(interactions, static interaction => Assert.Equal("copy", interaction.RowKey));
        Assert.All(interactions, static interaction => Assert.Equal(ClientEffectKinds.CopyToClipboard, interaction.Effect?.Kind));
        Assert.True(view.Events.TryGet(interactions[0].SourceEvent!.Value, out _));
    }

    [Fact]
    public void ARowsOwnEffectOnAComponentInNoRowIsRefused()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent("alone")
            .OnClick(nameof(UITestRowEffectController.Act))
            .InteractOnRow("click", "copy", CopyToClipboardEffect.Literal("text"))
        ));

        Assert.Contains("stands in no row", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEntrysEffectAnInteractionMayNotRunIsRefused()
        => _ = Assert.Throws<InvalidOperationException>(() => Compile(new MenuComponent("menu")
            .AddItem(new MenuItem { Id = "home", Title = "Home" })
            .OnItemClick("home", new NavigateEffect(new UINavigationRequest { Route = "/" }))
        ));

    [Fact]
    public async Task AContextMenusEntryRunsItsEffectsOnThePageAndAnotherItsCommand()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestRowEffectController()),
            application => application.Route<UITestRowEffectView, UITestRowEffectController>(Route)
        );
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UIClientRow message = page.Component("messages").Row("m1");

        UIClientCommandResult copy = await message.ContextMenu.Row("copy").ClickAsync(TestContext.Current.CancellationToken);

        Assert.False(copy.Sent);
        Assert.Equal([ClientEffectKinds.CopyToClipboard, ClientEffectKinds.ShowNotification], copy.Effects.Select(static effect => effect.Kind));
        Assert.Empty(page.Controller<UITestRowEffectController>().Acted);

        UIClientCommandResult delete = await message.ContextMenu.Row("delete").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(delete.Succeeded, delete.Error);
        Assert.Equal(["delete:m1"], page.Controller<UITestRowEffectController>().Acted);
    }

    [Fact]
    public async Task ASplitButtonsEntryRunsItsEffectOnThePageAndAnotherItsCommand()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestRowEffectController()),
            application => application.Route<UITestRowEffectSplitView, UITestRowEffectController>(Route)
        );
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UIClientComponent menu = page.Component("split").Menu;

        UIClientCommandResult copy = await menu.Row("copy").ClickAsync(TestContext.Current.CancellationToken);
        UIClientCommandResult delete = await menu.Row("delete").ClickAsync(TestContext.Current.CancellationToken);

        Assert.False(copy.Sent);
        Assert.Equal(ClientEffectKinds.CopyToClipboard, Assert.Single(copy.Effects).Kind);
        Assert.True(delete.Succeeded, delete.Error);
        Assert.Equal(["delete:"], page.Controller<UITestRowEffectController>().Acted);
    }

    [Fact]
    public async Task PerRowEffectMarksOnlyItsMatchingRowAsHavingClickAndChooseRunsItemClickEffect()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestRowEffectController()),
            application => application.Route<UITestRowEffectChoiceView, UITestRowEffectController>(Route)
        );
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(page.Component("selective").Row("copy").Root.HasEvent(EventNames.Click));
        Assert.False(page.Component("selective").Row("quiet").Root.HasEvent(EventNames.Click));

        UIClientCommandResult chosen = await page.Component("choosable").Row("one").ChooseAsync(TestContext.Current.CancellationToken);

        Assert.True(chosen.Succeeded, chosen.Error);
        Assert.Equal("one", page.Controller<UITestRowEffectController>().Chosen);
        Assert.Equal(ClientEffectKinds.CopyToClipboard, Assert.Single(chosen.Effects).Kind);
    }

    private static CompiledView Compile(IVisualComponent content)
        => UIViewCompiler.Compile(new UITestRowEffectContentView(content), typeof(UITestRowEffectController));
}

internal sealed class UITestRowEffectContentView(IVisualComponent content) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.row-effects.content";

    protected override IVisualComponent CreateContent()
        => content;
}

internal sealed class UITestRowEffectView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.row-effects";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent("messages")
            .BindItems(nameof(UITestRowEffectController.Messages))
            .SetTemplate(new SurfaceComponent()
                .SetContextMenu(new MenuComponent()
                    .BindItems(nameof(UITestRowEffectMessage.Actions), UIBindingScope.Relative)
                    .OnItemClick(nameof(UITestRowEffectController.Act), UIAction.ArgCurrentItemKey("action"), UIAction.ArgParent("id", nameof(UITestRowEffectMessage.Id)))
                    .OnItemClick("copy", CopyToClipboardEffect.ValueOf("text"))
                    .OnItemClick("copy", new ShowNotificationEffect("Copied."))
                )
                .SetContent(new ParagraphComponent("text").BindDescription(nameof(UITestRowEffectMessage.Text), UIBindingScope.Relative))
            );
}

internal sealed class UITestRowEffectSplitView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.row-effects.split";

    protected override IVisualComponent CreateContent()
        => new SplitButtonComponent("split")
            .SetTitle("More")
            .AddItem(new MenuItem { Id = "copy", Title = "Copy" })
            .AddItem(new MenuItem { Id = "delete", Title = "Delete" })
            .OnItemClickWithItemKey(nameof(UITestRowEffectController.Act), "action")
            .OnItemClick("copy", CopyToClipboardEffect.Literal("text"));
}

internal sealed class UITestRowEffectChoiceView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.row-effects.choice";

    protected override IVisualComponent CreateContent()
        => new StackPanelComponent()
            .AddChild(new ItemsViewComponent("selective")
                .SetItems([new TextItem { Id = "copy", Title = "Copy" }, new TextItem { Id = "quiet", Title = "Quiet" }])
                .OnItemClick("copy", CopyToClipboardEffect.Literal("copied"))
            )
            .AddChild(new ItemsViewComponent("choosable")
                .SetSelectionMode(NE.Standard.UI.Primitives.Styling.UISelectionMode.One)
                .BindSelectedKey<UITestRowEffectController>(static x => x.Chosen)
                .SetItems([new TextItem { Id = "one", Title = "One" }, new TextItem { Id = "two", Title = "Two" }])
                .OnItemClick(CopyToClipboardEffect.Literal("chosen"))
            );
}

internal sealed partial class UITestRowEffectMessage(string id, string text) : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string Text { get; set; } = text;

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> Actions { get; } = [new MenuItem { Id = "copy", Title = "Copy" }, new MenuItem { Id = "delete", Title = "Delete" }];
}

internal sealed partial class UITestRowEffectController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<UITestRowEffectMessage> Messages { get; } = [new("m1", "See you at five.")];

    [RecursiveMember]
    public partial string? Chosen { get; set; }

    public System.Collections.Generic.List<string> Acted { get; } = [];

    [UICommand]
    internal void Act(string action, string? id = null)
        => Acted.Add($"{action}:{id}");
}
