using System.Text.Json;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Metadata validation and UTF-8 serialization stay idempotent across repeated validations and shell renders.
/// </summary>
public sealed class WebRenderMetadataSerializationTests
{
    [Fact]
    public async Task RepeatedValidationAndSerializationDoNotDuplicateTargetsOrExposedProperties()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<ValidationTargetView>();

        var propId = metadata.RegisterProperty("test.box", new UIProperty("Value"), WebDomOperation.Text());
        UIPropertyAddress exposed = new(new UIComponentId(999), new UIProperty("Value"));
        metadata.ExposeProperty(exposed);
        metadata.RegisterRenderedProperty(exposed, propId);

        metadata.Validate();
        var first = WebShellRenderer.SerializeMetadata(metadata);
        var second = WebShellRenderer.SerializeMetadata(metadata);

        Assert.Equal(first, second);

        using JsonDocument doc = JsonDocument.Parse(second);
        Assert.Equal(1, doc.RootElement.GetProperty("validationTargets").GetArrayLength());
        Assert.Equal(1, doc.RootElement.GetProperty("exposedProperties").GetArrayLength());
    }

    private sealed class ValidationTargetView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.validation-target-idempotency";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextInputComponent("email")
                    .BindValue(nameof(RenderedViewController.Text))
                    .Required("form.required")
                    .ValidationInto("email-error", TextComponent.TitleProperty)
                )
                .AddChild(new TextComponent("email-error"));
    }
}
