using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A multi-select drawn as badges is the chips' field and list with each chip its option's badge on the first paint — its look, its words and
/// its remove inside it — and the list drawing each badge at the start of its row; an option with no badge words stands as a badge of
/// its title, and a typed value as a badge of no look of its own.
/// </summary>
public sealed class MultiSelectBadgesRenderTests
{
    [Fact]
    public async Task TheRootWearsTheMultiSelectsShellAndSaysItsChipsAreBadges()
    {
        var root = RenderedView.FirstTag(await ComponentAsync("labels"));

        Assert.Contains("class=\"ui-multi-select ui-select ui-badge-select", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChipIsItsOptionsBadgeWithItsLookItsWordsAndItsRemoveInside()
    {
        var chip = Chip(await ComponentAsync("labels"), "bug");
        var tag = RenderedView.FirstTag(chip);

        Assert.Contains("ui-multi-select__chip ui-badge ui-badge-variant--danger", tag, StringComparison.Ordinal);
        Assert.Contains("ui-badge-fill--tinted", tag, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.BadgeTitle, tag, StringComparison.Ordinal);
        Assert.Contains("ui-multi-select__chip-label\"", chip, StringComparison.Ordinal);
        Assert.Contains(">bug</span>", chip, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Remove bug\"", chip, StringComparison.Ordinal);

        // Inside the badge: the chip's own element closes after its remove.
        Assert.True(chip.IndexOf("ui-multi-select__chip-remove", StringComparison.Ordinal) < chip.LastIndexOf("</span>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AChipCarriesItsOptionsOwnColourAndIcon()
    {
        var tag = RenderedView.FirstTag(Chip(await ComponentAsync("labels"), "docs"));

        Assert.Contains("--ui-badge-color:", tag, StringComparison.Ordinal);
        Assert.Contains("ui-badge--colored", tag, StringComparison.Ordinal);
        Assert.Contains("data-ui-badge-icon", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOptionWithNoBadgeWordsStandsAsASurfaceBadgeOfItsTitle()
    {
        var chip = Chip(await ComponentAsync("labels"), "roadmap");
        var tag = RenderedView.FirstTag(chip);

        Assert.Contains("ui-badge-variant--surface", tag, StringComparison.Ordinal);
        Assert.Contains("ui-text-type--overline", tag, StringComparison.Ordinal);
        Assert.Contains(">Roadmap</span>", chip, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATypedValueStandsAsABadgeOfItsOwnWords()
    {
        var chip = Chip(await ComponentAsync("typed"), "later");

        Assert.Contains("ui-badge ui-badge-variant--surface", RenderedView.FirstTag(chip), StringComparison.Ordinal);
        Assert.Contains(">later</span>", chip, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheListDrawsEachBadgeAtTheStartOfItsRow()
    {
        var options = RenderedView.From(await ComponentAsync("labels"), "ui-select__option");
        var first = options[..options.IndexOf("ui-select__option", options.IndexOf('>', StringComparison.Ordinal), StringComparison.Ordinal)];

        Assert.Contains("ui-text--badge-inline", first, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-text--badge-trailing", first, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMultiSelectsChipStaysItsWordsOnTheSelectionsTint()
    {
        var chip = Chip(await ComponentAsync("plain"), "bug");

        Assert.Contains("class=\"ui-multi-select__chip\"", RenderedView.FirstTag(chip), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-badge", chip, StringComparison.Ordinal);
    }

    /// <summary>The render from the component's root, found by its authored id, to the next field.</summary>
    private static async Task<string> ComponentAsync(string name)
    {
        var html = await RenderedView.RenderAsync<BadgesView>().ConfigureAwait(true);
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        var root = html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
        var next = root.IndexOf("class=\"ui-multi-select ", root.IndexOf('>', StringComparison.Ordinal), StringComparison.Ordinal);

        return next < 0 ? root : root[..root.LastIndexOf('<', next, StringComparison.Ordinal)];
    }

    /// <summary>One chip, from its own tag to the next chip or the placeholder after the last.</summary>
    private static string Chip(string field, string key)
    {
        var at = field.IndexOf($"{WebAttributes.SelectChip}=\"{key}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No chip for {key}.");

        var chip = field[field.LastIndexOf('<', at, StringComparison.Ordinal)..];
        var next = chip.IndexOf($"{WebAttributes.SelectChip}=\"", chip.IndexOf('>', StringComparison.Ordinal), StringComparison.Ordinal);
        var end = next < 0 ? chip.IndexOf("ui-select__placeholder", StringComparison.Ordinal) : next;

        return chip[..chip.LastIndexOf('<', end, StringComparison.Ordinal)];
    }

    [Fact]
    public async Task ATemplateOfTheAuthorsOwnStaysWhateverTheVariant()
    {
        var options = RenderedView.From(await ComponentAsync("own"), "ui-select__option");

        Assert.Contains("ui-text--badge-trailing", options, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-text--badge-inline", options, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AButtonMultiSelectRendersAsAButtonTriggerWithTheChosenCountBadge()
    {
        var button = await ComponentAsync("filter");
        var root = RenderedView.FirstTag(button);

        Assert.Contains("class=\"ui-multi-select ui-multi-select--button ui-button ui-button--ghost", root, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TextBadgeTitle, root, StringComparison.Ordinal);
        Assert.Contains("<button class=\"ui-split-button__main\"", button, StringComparison.Ordinal);
        Assert.Contains("ui-badge-variant--primary", button, StringComparison.Ordinal);
        Assert.Contains(">2</span>", button, StringComparison.Ordinal);
        Assert.Contains("ui-text--badge-inline", RenderedView.From(button, "ui-select__option"), StringComparison.Ordinal);
    }

    internal sealed class BadgesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.multi-select-badges-render";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MultiSelectComponent("labels")
                    .SetVariant(UIMultiSelectVariant.Badges)
                    .SetTitle("Labels")
                    .SetOptions(Labels())
                    .SetValue(["bug", "docs", "roadmap"])
                )
                .AddChild(new MultiSelectComponent("typed").SetVariant(UIMultiSelectVariant.Badges).SetTitle("Typed").SetAllowFreeText().SetOptions(Labels()).SetValue(["later"]))
                .AddChild(new MultiSelectComponent("plain").SetTitle("Plain").SetOptions(Labels()).SetValue(["bug"]))
                .AddChild(new MultiSelectComponent("own")
                    .SetTemplate(new DefaultTextTemplate(binds: true).SetBadgePlacement(UITextBadgePlacement.Trailing))
                    .SetVariant(UIMultiSelectVariant.Badges)
                    .SetTitle("Own")
                    .SetOptions(Labels())
                )
                .AddChild(new TextInputComponent("search")
                    .AddTrailingAction(new MultiSelectComponent("filter")
                        .SetVariant(UIMultiSelectVariant.Button)
                        .SetIcon("ne-tag")
                        .SetTooltip("Tags")
                        .SetOptions(Labels())
                        .SetValue(["bug", "docs"])
                    )
                );

        private static OptionItem[] Labels()
            => [
                new() { Id = "bug", BadgeTitle = "bug", BadgeVariant = UIBadgeVariant.Danger, BadgeFill = UIBadgeFill.Tinted, Description = "Something is not working" },
                new() { Id = "docs", BadgeTitle = "docs", BadgeColor = UIThemeColor.FromStyle(UIColorStyle.Success), BadgeIcon = "ne-file" },
                new() { Id = "roadmap", Title = "Roadmap" }
            ];
    }
}
