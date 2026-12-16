using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>One command marked as it waits, the default, and one that turned the mark off.</summary>
internal sealed partial class PendingMarkController : UIControllerBase
{
    [UICommand]
    public void Save()
    {
    }

    [UICommand(ShowsPending = false)]
    public void Quiet()
    {
    }
}

/// <summary>
/// A command's <see cref="UICommandAttribute.ShowsPending"/> reaches the page on the event that runs it: said only where it is off,
/// so the page marks a slow press by default.
/// </summary>
public sealed class PendingMarkRenderTests
{
    [Fact]
    public async Task AnEventCarriesItsCommandsPendingMark()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<PendingView, PendingMarkController>();

        Assert.Equal([true, false], metadata.Events.Select(static compiledEvent => compiledEvent.ShowsPending));
    }

    [Fact]
    public async Task TheShellWritesTheMarkOnlyWhereItIsOff()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<PendingView, PendingMarkController>();

        using JsonDocument json = JsonDocument.Parse(WebShellRenderer.SerializeMetadata(metadata));
        JsonElement[] events = [.. json.RootElement.GetProperty("events").EnumerateArray()];

        Assert.Equal(2, events.Length);
        Assert.False(events[0].TryGetProperty("showsPending", out _));
        Assert.False(events[1].GetProperty("showsPending").GetBoolean());
    }

    private sealed class PendingView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-pending-mark";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ButtonComponent().SetTitle("Save").OnClick(nameof(PendingMarkController.Save)))
                .AddChild(new ButtonComponent().SetTitle("Quiet").OnClick(nameof(PendingMarkController.Quiet)));
    }
}
