using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Shell.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A closed list of options kept as a <c>static readonly</c> list serves every select that shows it, on one page and on the next.
/// </summary>
public sealed class UIHostSharedOptionsTests
{
    private const string Route = "/shared-options";

    [Fact]
    public async Task OneStaticListServesSeveralSelectsOnSeveralPages()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: application => _ = application.Route<UISharedOptionsView, UISharedOptionsController>(Route));

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-2");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(second.Runtime);
    }
}

internal sealed class UISharedOptionsController : UIControllerBase;

internal sealed class UISharedOptionsView : UIViewBase, IUIViewDefinition
{
    private static readonly IReadOnlyList<OptionItem> Tiers =
    [
        new OptionItem { Id = "low", Title = "Low" },
        new OptionItem { Id = "high", Title = "High" }
    ];

    public static string ViewKey => "test.shared-options";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new SelectComponent("first").SetOptions(Tiers))
            .AddChild(new MultiSelectComponent("second").SetOptions(Tiers))
            .AddChild(new RadioGroupComponent("third").SetOptions(Tiers));
}
