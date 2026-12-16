using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A row's own effect reaches the page with the key of the row it answers inside its event's address, so the event pipeline runs it in
/// place of the command for that key alone; an interaction for any row writes no key at all.
/// </summary>
public sealed class RowEffectRenderTests
{
    [Fact]
    public async Task ARowsOwnEffectWritesItsKeyInItsEventsAddress()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<RowEffectView>();

        using JsonDocument json = JsonDocument.Parse(WebShellRenderer.SerializeMetadata(metadata));
        JsonElement[] interactions = [.. json.RootElement.GetProperty("interactions").EnumerateArray()];
        JsonElement[] keyed = [.. interactions.Where(static interaction => interaction.GetProperty("sourceEvent").TryGetProperty("rowKey", out _))];

        Assert.NotEmpty(keyed);
        Assert.All(keyed, static interaction => Assert.Equal("copy", interaction.GetProperty("sourceEvent").GetProperty("rowKey").GetString()));
        _ = Assert.Single(interactions, static interaction => !interaction.GetProperty("sourceEvent").TryGetProperty("rowKey", out _));
    }

    private sealed class RowEffectView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-row-effect";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MenuComponent("menu")
                    .AddItem(new MenuItem { Id = "copy", Title = "Copy" })
                    .AddItem(new MenuItem { Id = "delete", Title = "Delete" })
                    .OnItemClick(nameof(RenderedViewController.Act))
                    .OnItemClick("copy", CopyToClipboardEffect.Literal("text"))
                )
                .AddChild(new ButtonComponent("reset").InteractOn("click", new ShowNotificationEffect("Reset.")));
    }
}
