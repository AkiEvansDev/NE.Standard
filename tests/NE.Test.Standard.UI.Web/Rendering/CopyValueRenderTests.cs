using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A value-copying interaction reaches the page as its kind, its source and its target, and nothing to choose between: the interaction
/// engine copies whatever the source holds, live while the reader drags.
/// </summary>
public sealed class CopyValueRenderTests
{
    [Fact]
    public async Task ACopyRendersItsSourceAndTargetProperties()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<CopyView>();

        WebRenderInteractionMetadata interaction = Assert.Single(metadata.Interactions);

        Assert.Equal(UIInteractionActionKind.CopyValue, interaction.ActionKind);
        Assert.Equal(UIInteractionSourceKind.Property, interaction.SourceKind);
        Assert.NotNull(interaction.Source);
        Assert.NotNull(interaction.Target);
        Assert.Null(interaction.Effect);
    }

    [Fact]
    public async Task TheShellWritesTheCopyAsItsKindsName()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<CopyView>();
        WebRenderInteractionMetadata rendered = Assert.Single(metadata.Interactions);

        using JsonDocument json = JsonDocument.Parse(WebShellRenderer.SerializeMetadata(metadata));
        JsonElement interaction = Assert.Single(json.RootElement.GetProperty("interactions").EnumerateArray().ToArray());

        Assert.Equal("CopyValue", interaction.GetProperty("actionKind").GetString());
        Assert.Equal(rendered.Source!.PropertyId, interaction.GetProperty("source").GetProperty("propertyId").GetString());
        Assert.Equal(rendered.Target!.PropertyId, interaction.GetProperty("target").GetProperty("propertyId").GetString());
        Assert.Equal(JsonValueKind.Null, interaction.GetProperty("trueValue").ValueKind);
    }

    [Fact]
    public async Task ACopyCarriesItsTargetsAuthoredValueForASourceThatHoldsNothing()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<TitleCopyView>();

        using JsonDocument json = JsonDocument.Parse(WebShellRenderer.SerializeMetadata(metadata));
        JsonElement interaction = Assert.Single(json.RootElement.GetProperty("interactions").EnumerateArray().ToArray());

        Assert.Contains("Untitled release", interaction.GetProperty("falseValue").GetRawText(), System.StringComparison.Ordinal);
    }

    private sealed class TitleCopyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-copy-value-title";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("name"))
                .AddChild(new TextComponent()
                    .SetTitle("Untitled release")
                    .InteractCopyValue("name", ITextBaseComponent.TitleProperty)
                );
    }

    private sealed class CopyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-copy-value";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SliderComponent("dim").SetRange(0, 0.9m).SetStep(0.05m))
                .AddChild(new ContainerComponent("picture")
                    .SetBackgroundImage("/picture.jpg")
                    .InteractCopyValue("dim", ISurfaceComponent.BackgroundImageDimProperty)
                );
    }
}
