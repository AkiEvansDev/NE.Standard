using System;
using System.Text.Json;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A surface's <c>OnClickShowImage</c> makes it pressable and compiles to an interaction the page runs with no round trip: the
/// lightbox's effect, aimed at the surface itself, with its rows where asked.
/// </summary>
public sealed class ShowImageRenderTests
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task AClickThatShowsAPictureCompilesToAnInteractionOnThePage()
    {
        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<PhotosView>();

        Assert.Equal(2, metadata.Interactions.Count);

        foreach (WebRenderInteractionMetadata interaction in metadata.Interactions)
        {
            Assert.Equal(EventNames.Click, interaction.SourceEvent?.EventName);
            Assert.Equal(ClientEffectKinds.ShowImage, interaction.Effect?.Kind);
        }

        using JsonDocument single = JsonDocument.Parse(JsonSerializer.Serialize(metadata.Interactions[0].Effect, WebOptions));
        using JsonDocument rows = JsonDocument.Parse(JsonSerializer.Serialize(metadata.Interactions[1].Effect, WebOptions));

        Assert.False(single.RootElement.GetProperty("rows").GetBoolean());
        Assert.True(rows.RootElement.GetProperty("rows").GetBoolean());
        Assert.Equal(single.RootElement.GetProperty("target").GetProperty("id").GetInt32(), metadata.Interactions[0].SourceEvent?.ComponentId.Value);
        Assert.Contains("ui-surface--clickable", RenderedView.FirstTag(RenderedView.From(html, "ui-surface")), StringComparison.Ordinal);
    }

    internal sealed class PhotosView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-show-image";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SurfaceComponent("cover")
                    .SetContent(new ImageComponent().SetSource("/images/cover.jpg"))
                    .OnClickShowImage()
                )
                .AddChild(new ItemsViewComponent("photos")
                    .SetItems([new TextItem { Id = "a", Title = "/images/a.jpg", IsContent = true }, new TextItem { Id = "b", Title = "/images/b.jpg", IsContent = true }])
                    .SetTemplate(new SurfaceComponent("photo")
                        .SetContent(new ImageComponent().BindSource(nameof(TextItem.Title), UIBindingScope.Relative))
                        .OnClickShowImage(amongRows: true)
                    )
                );
    }
}
