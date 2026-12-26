using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>
/// A preset that stands a thing on a measure the stylesheet owns writes the measure again as a number — a control's height, a glyph's,
/// the drawer toggle's place, a list row's inset, the scrollbar's room — and each copy has to be the stylesheet's value.
/// </summary>
public sealed partial class PresetMeasureSyncTests
{
    private const double RemPixels = 16;

    [Fact]
    public void APageHeadersPhoneNameLeavesItsInsetToTheStylesheet()
    {
        // The theme moves the title's line, so the inset is the stylesheet's (FirstLineOnControl), not a number here.
        StackPanelComponent cell = UIPage.Header("Servers", null, UIIconButtons.Search()).Children.OfType<StackPanelComponent>().First();

        Assert.Equal(UISize.Medium, cell.FirstLineOnControl);
        Assert.Contains("--line-on-medium > [data-ui-id]:first-child {\n    .ui-responsive-property(margin, --ui-margin, ~\"calc((@{ui-control-height} - 1lh) / 2) 0 0\");", Styles("components", "ui-stack-panel.less").Replace("\r\n", "\n", System.StringComparison.Ordinal), System.StringComparison.Ordinal);
    }

    [Fact]
    public void APageHeadersLeadingCellLeavesTheNameAGlyphsInsetAfterTheGlyph()
    {
        IVisualComponent cell = UIPage.Header(UIIconButtons.Back(), "Invoice").Children[0];

        Assert.Equal((Token("ui-control-height") - Token("ui-glyph-md-lg")) / 2, cell.Margin!.Value.Md!.Value.Right);
    }

    [Fact]
    public void APageHeadersPaddingStandsItsControlsOnTheDrawerTogglesMiddle()
    {
        var drawers = Styles("core", "side-drawers.less");
        Match toggle = ToggleRegex().Match(drawers);
        Match wide = WideToggleRegex().Match(drawers);

        Assert.True(toggle.Success && wide.Success, "side-drawers.less no longer places the drawer toggle as this test reads it.");

        var height = Rem(toggle.Groups["height"].Value);
        var phoneTop = Token(toggle.Groups["top"].Value);
        var wideTop = Rem(wide.Groups["top"].Value);
        UIResponsive<UIThickness> padding = UIPage.Header("Servers").Padding!.Value;
        var control = Token("ui-control-height");

        Assert.Equal(phoneTop + (height / 2) - (control / 2), padding.Base.Top);
        Assert.Equal(wideTop + (height / 2) - (control / 2), padding.Md!.Value.Top);
    }

    [Fact]
    public void AStripIsSetInByAListRowsInset()
    {
        Match row = RowInsetRegex().Match(Styles("components", "ui-items-view.less"));

        Assert.True(row.Success, "ui-items-view.less no longer sets a row's inset as this test reads it.");
        Assert.Equal(Token(row.Groups["inline"].Value), UIPage.Header(UIHeaderSize.Strip, null, "Files").Padding!.Value.Base.Left);
    }

    [Fact]
    public void ALabelsGapIsTheInputRootsGapUnderItsCaption()
    {
        Match root = InputRootGapRegex().Match(Styles("mixins", "field.less"));

        Assert.True(root.Success, "field.less no longer sets the input root's gap as this test reads it.");
        Assert.Equal(Token(root.Groups["gap"].Value), UIPage.Labelled("Mode", new ImageComponent()).Spacing?.Base);
    }

    [Fact]
    public void AQuoteEndingInACrossPadsItsEndByTheSmallGlyphsHang()
    {
        // ui-button.less: a small quiet icon's glyph box and size, the hang half their difference.
        var buttons = Styles("components", "ui-button.less");

        Assert.Contains("--ui-glyph-box: @ui-control-height-sm;\n        --ui-glyph-size: @ui-glyph-md;", buttons.Replace("\r\n", "\n", System.StringComparison.Ordinal), System.StringComparison.Ordinal);
        Assert.Equal((Token("ui-control-height-sm") - Token("ui-glyph-md")) / 2, UIText.Quote("Replying to Mira", "Can we move it?", closeCommand: "CancelReply").Padding!.Value.Base.Right);
    }

    [Fact]
    public void TheScrollbarsRoomIsTheStylesheetsDefault()
    {
        Match room = ScrollbarRoomRegex().Match(Styles("core", "scrollbar.less"));

        Assert.True(room.Success, "scrollbar.less no longer declares --ui-scrollbar-room in pixels.");
        Assert.Equal(ContainerComponent.ScrollbarRoom, double.Parse(room.Groups["pixels"].Value, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void QuietGlyphRowsKeepTheStylesheetsEntryGapBetweenAdjacentGrounds()
    {
        Match gap = ListEntryGapRegex().Match(Styles("core", "tokens.less"));

        Assert.True(gap.Success, "tokens.less no longer declares @ui-list-entry-gap in pixels.");

        var pixels = double.Parse(gap.Groups["pixels"].Value, CultureInfo.InvariantCulture);

        Assert.Equal(pixels, UIButtons.Toolbar(UIIconButtons.Undo(), UIIconButtons.Redo()).Spacing?.Base);
        Assert.Equal(pixels, UIDialogs.Header("edit", "Edit").Children.OfType<StackPanelComponent>().Single().Spacing?.Base);
        Assert.Equal(UILayoutLength.Absolute(Token("ui-control-height-sm")), Assert.IsType<ContainerComponent>(UIPage.Header(UIHeaderSize.Strip, UIIconButtons.Back(), "Files", null, UIButtons.Ghost("New")).Children[1]).Children[0].MinHeight!.Value.Base);
        Assert.Equal(UILayoutLength.Absolute(Token("ui-control-height")), Assert.IsType<ContainerComponent>(UIPage.Header(UIHeaderSize.Pane, UIIconButtons.Back(), "Files", null, UIIconButtons.Search()).Children[1]).Children[0].MinHeight!.Value.Base);
    }

    /// <summary>A size token of <c>core/tokens.less</c> in pixels.</summary>
    private static double Token(string name)
    {
        Match token = new Regex($@"@{Regex.Escape(name)}:\s*(?<rem>\d+(?:\.\d+)?)rem;").Match(Styles("core", "tokens.less"));

        Assert.True(token.Success, $"tokens.less no longer declares @{name} in rem.");

        return Rem(token.Groups["rem"].Value);
    }

    private static double Rem(string value)
        => double.Parse(value, CultureInfo.InvariantCulture) * RemPixels;

    private static string Styles(string folder, string file)
        => File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", folder, file));

    [GeneratedRegex(@"\.ui-shell__drawer-toggle \{[^}]*height: (?<height>\d+(?:\.\d+)?)rem;[^}]*margin: @(?<top>ui-space-\d) ")]
    private static partial Regex ToggleRegex();

    [GeneratedRegex(@"\.ui-shell__drawer-toggle\[data-ui-drawer-toggle=""right-side""\] \{\s*margin-top: (?<top>\d+(?:\.\d+)?)rem;")]
    private static partial Regex WideToggleRegex();

    [GeneratedRegex(@"A row's inset for the selected wash[^{]*\{\s*padding: @ui-space-\d @(?<inline>ui-space-\d);")]
    private static partial Regex RowInsetRegex();

    [GeneratedRegex(@"\.ui-input-root\([^)]*\) \{[^}]*gap: @(?<gap>ui-field-caption-gap|ui-space-\d);")]
    private static partial Regex InputRootGapRegex();

    [GeneratedRegex(@"--ui-scrollbar-room:\s*(?<pixels>\d+)px;")]
    private static partial Regex ScrollbarRoomRegex();

    [GeneratedRegex(@"@ui-list-entry-gap:\s*(?<pixels>\d+)px;")]
    private static partial Regex ListEntryGapRegex();
}
