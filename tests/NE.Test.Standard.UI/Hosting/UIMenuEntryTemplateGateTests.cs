using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestMenuTemplateController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> Entries { get; } =
    [
        new MenuItem { Id = "copy", Title = "Copy" },
        new MenuItem { Id = "caption", Title = "Edit", Kind = UIMenuItemKind.Header },
        new MenuItem { Id = "rule", Kind = UIMenuItemKind.Separator },
        new MenuItem { Id = "wrap", Title = "Wrap", Kind = UIMenuItemKind.Check },
        CreateSelect(),
        CreateGroup()
    ];

    public List<string> Ran { get; } = [];

    [UICommand]
    internal void Entry(string id)
        => Ran.Add(id);

    private static MenuItem CreateSelect()
    {
        MenuItem select = new() { Id = "size", Title = "Size", Kind = UIMenuItemKind.Select };

        select.Items.Add(new MenuItem { Id = "size-small", Title = "Small", Kind = UIMenuItemKind.Check });

        return select;
    }

    private static MenuItem CreateGroup()
    {
        MenuItem group = new() { Id = "share", Title = "Share" };

        group.Items.Add(new MenuItem { Id = "share-mail", Title = "Mail" });

        return group;
    }
}

/// <summary>A menu bound to the controller whose entries wear templates by their kind, one command hearing every click.</summary>
internal sealed class UITestMenuTemplateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.menu-templates";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new MenuComponent("menu")
                .BindItems(nameof(UITestMenuTemplateController.Entries))
                .OnItemClick(nameof(UITestMenuTemplateController.Entry), UIAction.ArgCurrentItemKey("id"))
            );
}

/// <summary>
/// A click raised on one of a menu's templates names an entry that template draws: the plain entry's template never runs a caption, a
/// rule, a check, a select or an entry opening others, and the check's template never a plain entry.
/// </summary>
public sealed class UIMenuEntryTemplateGateTests
{
    private const string Route = "/menu-templates";

    [Fact]
    public async Task ThePlainEntrysTemplateRunsNoOtherKindOfEntry()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMenuTemplateController controller) = await AttachAsync(testHost);
        UIComponentId plain = TemplateRoot(resolution, variant: null);

        foreach (var key in new[] { "caption", "rule", "wrap", "size", "share" })
            Assert.True((await ClickAsync(testHost, resolution, plain, key)).Refused, key);

        Assert.Empty(controller.Ran);

        Assert.True((await ClickAsync(testHost, resolution, plain, "copy")).Command.Success);
        Assert.Equal(["copy"], controller.Ran);
    }

    [Fact]
    public async Task TheChecksTemplateRunsOnlyACheck()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMenuTemplateController controller) = await AttachAsync(testHost);
        UIComponentId check = TemplateRoot(resolution, MenuComponent.CheckTemplateKey);

        Assert.True((await ClickAsync(testHost, resolution, check, "copy")).Refused);
        Assert.True((await ClickAsync(testHost, resolution, check, "wrap")).Command.Success);
        Assert.Equal(["wrap"], controller.Ran);
    }

    [Fact]
    public async Task ASubEntryRunsUnderTheEntryItStandsUnder()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestMenuTemplateController controller) = await AttachAsync(testHost);
        UIComponentId nested = TemplateRoot(resolution, MenuComponent.SubmenuTemplateKey);
        UIComponentId subEntry = resolution.CompiledView.Graph.GetRequiredSlot(nested, UIComponentSlotKind.Template).RootComponentId;

        Assert.True((await ClickAsync(testHost, resolution, subEntry, "share", "share-mail")).Command.Success);
        Assert.Equal(["share-mail"], controller.Ran);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestMenuTemplateView, UITestMenuTemplateController>(Route));

    private static async Task<(RuntimeResolution Resolution, UITestMenuTemplateController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestMenuTemplateController>(resolution.Runtime!.Controller));
    }

    /// <summary>The root of the menu's default template, or of one of its variants.</summary>
    private static UIComponentId TemplateRoot(RuntimeResolution resolution, string? variant)
    {
        UIComponentId menu = resolution.CompiledView.Graph.GetRequiredComponentId("menu");

        return variant is null
            ? resolution.CompiledView.Graph.GetRequiredSlot(menu, UIComponentSlotKind.Template).RootComponentId
            : resolution.CompiledView.Graph.GetRequiredSlot(menu, UIComponentSlotKind.TemplateVariant, variant).RootComponentId;
    }

    /// <summary>A click as the page raises it: on the template's root, with the keys of the rows it stands in.</summary>
    private static Task<UICommandExecutionResult> ClickAsync(UITestHost testHost, RuntimeResolution resolution, UIComponentId root, params object?[] keys)
    {
        CompiledUIEvent click = resolution.CompiledView.Events.All.Single(candidate => candidate.Address.ComponentId == root);

        return testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = click.Id, DynamicParameters = keys }, TestContext.Current.CancellationToken);
    }
}
