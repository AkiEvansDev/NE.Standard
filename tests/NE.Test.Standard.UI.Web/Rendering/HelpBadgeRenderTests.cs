using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// An input's help is its caption's badge: the help glyph alone, a plain badge, with the words as its tooltip. The help badge is no tab
/// stop — its words describe the field's control — and shows them on a press outside the field's box. Any other badge with a tooltip in
/// a caption outside any control is a tab stop named by its words; inside a field's box or a button it is not.
/// </summary>
public sealed partial class HelpBadgeRenderTests
{
    [Fact]
    public async Task SetHelpFillsTheCaptionsBadgeThatIsNoTabStopAndDescribesTheField()
    {
        var html = await RenderedView.RenderAsync<HelpView>();
        var field = RenderedView.From(html, "ui-text-input");
        var badge = RenderedView.From(RenderedView.From(field, "ui-input__header"), "ui-text__badge");
        var tag = RenderedView.FirstTag(badge);

        Assert.Contains("ui-badge-variant--plain", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-badge-variant--surface", tag, StringComparison.Ordinal);
        Assert.Contains("data-ui-tooltip=\"The name printed on the **card**\"", tag, StringComparison.Ordinal);
        Assert.Contains("data-ui-tooltip-press", tag, StringComparison.Ordinal);
        Assert.Contains("data-ui-event-boundary", tag, StringComparison.Ordinal);
        Assert.Contains("data-ui-help-badge", tag, StringComparison.Ordinal);
        // No stop ahead of the field: a dialog opened from the keyboard lands on the field itself.
        Assert.DoesNotContain("tabindex", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("role=", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label", tag, StringComparison.Ordinal);
        Assert.Contains("ui-icon-glyph--ne-help", badge, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-input__help", html, StringComparison.Ordinal);

        // The words a reader hears, not their Markdown, on an element the field's control names as its description.
        var description = RenderedView.From(badge, "ui-text__help");
        var id = DescriptionId(description);

        Assert.Contains(" hidden", RenderedView.FirstTag(description), StringComparison.Ordinal);
        Assert.StartsWith("The name printed on the card</span>", description[(description.IndexOf('>', StringComparison.Ordinal) + 1)..], StringComparison.Ordinal);
        Assert.Matches($"<input [^>]*aria-describedby=\"{id} ui-[^\"]+-validation\"", field);
    }

    [Fact]
    public async Task AHelpBadgeInsideAFieldsBoxAndOnACheckboxsLabelDescribesTheFieldToo()
    {
        var html = await RenderedView.RenderAsync<HelpView>();
        var checkboxBadge = RenderedView.FirstTag(RenderedView.From(RenderedView.From(html, "ui-checkbox"), "ui-text__badge"));

        Assert.Contains("data-ui-tooltip=\"Sent once a week\"", checkboxBadge, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", checkboxBadge, StringComparison.Ordinal);

        foreach (var words in (string[])["Six digits", "Sent once a week", "Billed monthly"])
        {
            Match description = Regex.Match(html, $"<span class=\"ui-text__help\" id=\"([^\"]+-help)\" hidden>{words}</span>");

            Assert.True(description.Success, $"No description holds \"{words}\".");
            Assert.Contains($"aria-describedby=\"{description.Groups[1].Value} ", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task AnotherCaptionBadgeWithWordsIsATabStopNamedByThem()
    {
        var html = await RenderedView.RenderAsync<HelpView>();
        var field = RenderedView.From(html, "ui-color-input");
        field = field[..field.IndexOf("class=\"ui-switch", StringComparison.Ordinal)];
        var tag = RenderedView.FirstTag(RenderedView.From(field, "ui-text__badge"));
        var checkbox = RenderedView.FirstTag(RenderedView.From(RenderedView.From(html, "ui-switch"), "ui-text__badge"));

        Assert.Contains("data-ui-tooltip-press", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-help-badge", tag, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", tag, StringComparison.Ordinal);
        Assert.Contains("role=\"button\"", tag, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Changes as we learn\"", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-text__help", field, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", checkbox, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABadgeInsideAFieldsBoxInAButtonOrWithNoWordsIsNoTabStop()
    {
        var html = await RenderedView.RenderAsync<HelpView>();

        Assert.DoesNotContain("tabindex", RenderedView.FirstTag(RenderedView.From(RenderedView.From(html, "ui-select"), "ui-text__badge")), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-tooltip-press", RenderedView.FirstTag(RenderedView.From(RenderedView.From(html, "ui-button"), "ui-text__badge")), StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", RenderedView.FirstTag(RenderedView.From(RenderedView.From(html, "ui-number-input"), "ui-text__badge")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task APushedTooltipMakesOnlyAMarkedCaptionBadgeThatIsNoHelpATabStopAndWritesTheHelpsDescription()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<HelpView>();
        WebDomOperation[] operations = [.. metadata.PropertyDefinitions.Single(static definition => definition.ComponentTypeKey == TextInputComponent.ComponentTypeKey && definition.PropertyName == "BadgeTooltip").Operations];

        Assert.Equal(WebAttributes.Tooltip, operations[0].Name);
        Assert.Contains(operations, static operation => operation.Name == "tabindex" && operation.Value == "0" && operation.Target == ".ui-text__badge[data-ui-tooltip-press]:not([data-ui-help-badge])" && operation.Optional);
        Assert.Contains(operations, static operation => operation.Name == "aria-label" && operation.Converter == WebDomConverters.InlineMarkupPlainText && operation.Optional);
        Assert.Contains(operations, static operation => operation.Kind == nameof(WebDomOperationKind.Text) && operation.Target == ".ui-text__help" && operation.Converter == WebDomConverters.InlineMarkupPlainText && operation.Optional);
    }

    private static string DescriptionId(string description)
    {
        Match match = IdPattern().Match(RenderedView.FirstTag(description));

        Assert.True(match.Success, "The help's description carries no id.");
        Assert.EndsWith("-help", match.Groups[1].Value, StringComparison.Ordinal);

        return match.Groups[1].Value;
    }

    [GeneratedRegex("id=\"([^\"]+)\"")]
    private static partial Regex IdPattern();

    internal sealed class HelpView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.help-badge";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent().SetTitle("Name").SetHelp("The name printed on the **card**"))
                .AddChild(new TextInputComponent().SetTitle("Code").SetTitlePlacement(UIInputTitlePlacement.Inside).SetHelp("Six digits"))
                .AddChild(new TextInputComponent().SetTitle("Note").SetBadgeIcon("ne-help").BindBadgeTooltip(nameof(RenderedViewController.Text)))
                .AddChild(new CheckboxComponent().SetTitle("Newsletter").SetHelp("Sent once a week"))
                .AddChild(new ColorInputComponent().SetTitle("Accent").SetBadgeTitle("beta").SetBadgeTooltip("Changes as we learn"))
                .AddChild(new SwitchComponent().SetTitle("Digest").SetBadgeIcon(UIGlyphs.Info).SetBadgeTooltip("Sent on Mondays"))
                .AddChild(new NumberInputComponent().SetTitle("Amount").SetBadgeTitle("new"))
                .AddChild(new SelectComponent().SetTitle("Plan").SetTitlePlacement(UIInputTitlePlacement.Inside).SetHelp("Billed monthly"))
                .AddChild(new ButtonComponent().SetTitle("Save").SetBadgeIcon("ne-help").SetBadgeTooltip("Saved to the draft"));
    }
}
