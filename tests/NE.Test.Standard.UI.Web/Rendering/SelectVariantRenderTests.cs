using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// <c>SelectComponent</c> supports <c>UISelectVariant.Field</c> (default) and <c>UISelectVariant.Quiet</c> (<c>ui-select--quiet</c>),
/// while <c>SearchComponent</c> and <c>MultiSelectComponent</c> do not expose <c>UISelectVariant</c>.
/// </summary>
public sealed class SelectVariantRenderTests
{
    [Fact]
    public async Task QuietSelectWearsModifierWhileFieldSelectOmitsIt()
    {
        var html = await RenderedView.RenderAsync<VariantView>().ConfigureAwait(true);
        var field = RenderedView.NamedTag(html, "field-select");
        var quiet = RenderedView.NamedTag(html, "quiet-select");

        Assert.DoesNotContain("ui-select--quiet", field, StringComparison.Ordinal);
        Assert.Contains("ui-select--quiet", quiet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UncaptionedQuietSelectBesideCaptionedFieldAlignsWithFieldBoxWhileUncaptionedSiblingBesideQuietSelectDoesNot()
    {
        var html = await RenderedView.RenderAsync<RowAlignmentView>().ConfigureAwait(true);
        var quietBesideField = RenderedView.NamedTag(html, "quiet-beside-field");
        var quietAlone = RenderedView.NamedTag(html, "quiet-alone");
        var switchBesideQuiet = RenderedView.NamedTag(html, "switch-beside-quiet");

        Assert.Contains("ui-field-aligned", quietBesideField, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned-box: var(--ui-field-box-medium)", quietBesideField, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-field-aligned", quietAlone, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-field-aligned", switchBesideQuiet, StringComparison.Ordinal);
    }

    [Fact]
    public void SearchComponentDoesNotExposeSelectVariant()
    {
        Assert.Null(typeof(SearchComponent).GetProperty(nameof(SelectComponent.Variant)));
        Assert.NotNull(typeof(SelectComponent).GetProperty(nameof(SelectComponent.Variant)));
    }

    internal sealed class VariantView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.select-variant";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SelectComponent("field-select").SetTitle("Mode").SetOptions([new OptionItem { Id = "auto", Title = "Auto" }, new OptionItem { Id = "turbo", Title = "Turbo" }]).SetValue("turbo"))
                .AddChild(new SelectComponent("quiet-select").SetVariant(UISelectVariant.Quiet).SetAccessibleName("Mode").SetOptions([new OptionItem { Id = "auto", Title = "Auto" }, new OptionItem { Id = "turbo", Title = "Turbo" }]).SetValue("turbo"));
    }

    internal sealed class RowAlignmentView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.select-variant-row";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Horizontal)
                    .AddChild(new TextInputComponent("host").SetTitle("Host"))
                    .AddChild(new SelectComponent("quiet-beside-field").SetVariant(UISelectVariant.Quiet).SetAccessibleName("Mode").SetOptions([new OptionItem { Id = "a", Title = "A" }, new OptionItem { Id = "b", Title = "B" }]))
                )
                .AddChild(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Horizontal)
                    .AddChild(new SelectComponent("quiet-alone").SetVariant(UISelectVariant.Quiet).SetAccessibleName("Mode").SetOptions([new OptionItem { Id = "a", Title = "A" }, new OptionItem { Id = "b", Title = "B" }]))
                    .AddChild(new SwitchComponent("switch-beside-quiet").SetTitle("Live"))
                );
    }
}
