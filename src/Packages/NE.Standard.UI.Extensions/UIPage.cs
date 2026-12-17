using System;
using System.Linq.Expressions;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Extensions;

/// <summary>
/// The regions a page is made of: its header band, a titled section, a thing under its label, a band, a reading column, and the
/// states a page or a pane stands in — empty, or showing what came of a press.
/// </summary>
public static class UIPage
{
    /// <summary>Builds a responsive page header band with <paramref name="title"/>, an optional muted <paramref name="description"/>, and <paramref name="trailing"/> actions.</summary>
    /// <remarks>
    /// Uses the title role and single-line truncated description on phones and promotes the title to the display role with up to three
    /// description lines from <see cref="UIResponsiveTier.Md"/>; wide trailing actions wrap below the header text only when horizontal
    /// room runs short.
    /// </remarks>
    public static ContainerComponent Header(UIPhrase title, UIPhrase? description = null, params IVisualComponent[] trailing)
    {
        PresetWords.Require(title);
        PresetWords.RequireIfGiven(description);

        return Header(null, new BandWords(title, description, null, null), trailing);
    }

    /// <summary>Builds a responsive page header band led by <paramref name="leading"/> before <paramref name="title"/>, <paramref name="description"/> and <paramref name="trailing"/> actions.</summary>
    public static ContainerComponent Header(IVisualComponent leading, UIPhrase title, UIPhrase? description = null, params IVisualComponent[] trailing)
    {
        ArgumentNullException.ThrowIfNull(leading);
        PresetWords.Require(title);
        PresetWords.RequireIfGiven(description);

        return Header(leading, new BandWords(title, description, null, null), trailing);
    }

    /// <summary>The band, its name and line written out or bound at the paths <paramref name="words"/> holds.</summary>
    private static ContainerComponent Header(IVisualComponent? leading, BandWords words, IVisualComponent[] trailing)
    {
        ArgumentNullException.ThrowIfNull(trailing);

        // Non-compact trailing controls wrap under the words only when actual horizontal room runs short; compact icon strips stay on the name's row.
        var wraps = NeedsEndsWrap(trailing);

        // The name and the line twice, one of each pair shown on either side of the medium breakpoint: a text's role and a
        // paragraph's cap on its lines do not change with the width.
        UIResponsive<UIVisibility> phone = UIResponsive<UIVisibility>.Create(UIVisibility.Visible, md: UIVisibility.Collapsed);
        UIResponsive<UIVisibility> wide = UIResponsive<UIVisibility>.Create(UIVisibility.Collapsed, md: UIVisibility.Visible);

        // The content's 24 px edge, on which an action at either end stands its glyph (GlyphEdge); the shell's drawer toggle band
        // replaces the start padding with its own step.
        ContainerComponent header = new ContainerComponent()
            // The name's line on the shell's drawer toggle's middle: 10 on a phone (the toggle 12 down and 36 tall), 20 from md (the
            // toggle 22 down, side-drawers.less).
            .SetPadding(UIResponsive<UIThickness>.Create(UIThickness.All(24, 10, 16, 4), md: UIThickness.All(24, 20, 24, 4)));

        // On a phone a name too long for its row wraps under itself rather than losing its end, its first line level with the far
        // end, which stands at the row's top: the stylesheet stands that line on a control's middle, whatever line the theme gives the
        // title (an inset written here as a number moved with it). A wrapped display name would push the page down, so it wraps at a
        // title's size.
        StackPanelComponent phoneTitle = new StackPanelComponent()
            .SetOrientation(UIOrientation.Vertical)
            .SetFirstLineOnControl(UISize.Medium)
            .SetVerticalAlignment(UIAlignment.Start)
            .SetVisibility(phone)
            .AddChild(HeaderTitle(words).AsTitle().SetTitleWrap(true));

        TextComponent wideTitle = HeaderTitle(words)
            .AsDisplay()
            .SetVerticalAlignment(UIAlignment.Center)
            .SetVisibility(wide);

        var hasQuietGlyph = Array.Exists(trailing, IsQuietGlyph);

        if (wraps)
        {
            StackPanelComponent wordsBlock = new StackPanelComponent()
                .SetOrientation(UIOrientation.Vertical)
                .SetVerticalAlignment(UIAlignment.Start)
                .AddChild(phoneTitle)
                .AddChild(wideTitle);

            if (words.HasDescription)
            {
                ParagraphComponent phoneDescription = HeaderLine(words, 1, phone);

                _ = wordsBlock
                    .AddChild(words.DescriptionPath is null ? phoneDescription.SetTooltip(words.Description) : phoneDescription.BindTooltip(words.DescriptionPath, words.Scope).SetTooltipPlain(true).AsContent(ITooltipComponent.TooltipProperty))
                    .AddChild(HeaderLine(words, 3, wide));
            }

            StackPanelComponent far = new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetGlyphEdge(UIAlignment.End)
                .SetSpacing(hasQuietGlyph ? UIResponsive<double>.FromValue(QuietGlyphSpacing) : UIResponsive<double>.Create(8, md: 12))
                .SetWrap(true)
                .SetHorizontalAlignment(UIAlignment.End)
                .SetVerticalAlignment(UIAlignment.Start)
                .SetControlOnTextLine(UIResponsive<UITextType>.Create(UITextType.Title, md: UITextType.Display))
                .AddChildren(trailing);

            if (leading is null)
                return header.SetWrapEnds(true).AddChild(wordsBlock).AddChild(far);

            StackPanelComponent leadingCell = new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetGlyphEdge(UIAlignment.Start)
                .SetMargin(UIResponsive<UIThickness>.Create(UIThickness.All(0, 0, 4, 0), md: UIThickness.All(0, 0, LeadingGlyphInset, 0)))
                .SetVerticalAlignment(UIAlignment.Start)
                .SetControlOnTextLine(UIResponsive<UITextType>.Create(UITextType.Title, md: UITextType.Display))
                .AddChild(leading)
                .SetPlacement(1, 1, 1, 1);

            ContainerComponent body = new ContainerComponent()
                .SetWrapEnds(true)
                .SetPlacement(2, 1, 23, 1)
                .AddChild(wordsBlock)
                .AddChild(far);

            return header
                .SetColumn(1, UIGridUnit.Auto())
                .AddChild(UILayout.FollowVisibility(leadingCell, leading))
                .AddChild(body);
        }

        // The name's columns: after the leading action, before the far end.
        var first = leading is null ? 1 : 2;
        var span = (trailing.Length == 0 ? 25 : 24) - first;

        // First in the band's order, as it stands, so the keyboard reaches it before the far end; at the row's top, level with the far
        // end and, on a phone, with the drawer toggle. From md the name stands as far after it as the glyph inside it. The cell is shown
        // as the action is, so an action shown only on a phone takes its gap with it and leaves the name on the content's edge.
        if (leading is not null)
        {
            StackPanelComponent cell = new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetGlyphEdge(UIAlignment.Start)
                .SetMargin(UIResponsive<UIThickness>.Create(UIThickness.All(0, 0, 4, 0), md: UIThickness.All(0, 0, LeadingGlyphInset, 0)))
                .SetVerticalAlignment(UIResponsive<UIAlignment>.Create(UIAlignment.Start, md: UIAlignment.Center))
                .AddChild(leading)
                .SetPlacement(1, 1, 1, 1);

            _ = header.SetColumn(1, UIGridUnit.Auto()).AddChild(UILayout.FollowVisibility(cell, leading));
        }

        _ = header
            .AddChild(phoneTitle.SetPlacement(first, 1, span, 1))
            .AddChild(wideTitle.SetPlacement(first, 1, span, 1));

        // A paragraph rather than a text, which has no cap on its lines. On a phone it runs under the far end too, its whole words a
        // long press away (its tooltip), since the one line cuts them; under the name, never under the leading action.
        if (words.HasDescription)
        {
            ParagraphComponent description = HeaderLine(words, 1, phone);

            _ = header
                .AddChild((words.DescriptionPath is null ? description.SetTooltip(words.Description) : description.BindTooltip(words.DescriptionPath, words.Scope).SetTooltipPlain(true).AsContent(ITooltipComponent.TooltipProperty)).SetPlacement(first, 2, 25 - first, 1))
                .AddChild(HeaderLine(words, 3, wide).SetPlacement(first, 2, span, 1));
        }

        if (trailing.Length == 0)
            return header;

        // The last column as wide as what stands in it, so the name keeps the rest — a third of the band given to one switch
        // left the name a few letters and an ellipsis. Icons stay on the name's row on a phone as well: folded under the line they
        // took a third of a phone's height.
        UIGridPlacement end = UIGridPlacement.At(24, 1, 1, 1);
        UIThickness beside = UIThickness.All(12, 0, 0, 0);

        return header
            .SetColumn(24, UIGridUnit.Auto())
            .AddChild(new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetGlyphEdge(UIAlignment.End)
                .SetSpacing(hasQuietGlyph ? UIResponsive<double>.FromValue(QuietGlyphSpacing) : UIResponsive<double>.Create(8, md: 12))
                .SetWrap(false)
                .SetMargin(UIResponsive<UIThickness>.Create(UIThickness.All(8, 0, 0, 0), md: beside))
                .SetHorizontalAlignment(UIAlignment.End)
                .SetVerticalAlignment(UIResponsive<UIAlignment>.Create(UIAlignment.Start, md: UIAlignment.Center))
                .AddChildren(trailing)
                .SetPlacement(UIResponsive<UIGridPlacement>.Create(end))
            );
    }

    /// <summary>Whether <paramref name="trailing"/> can outgrow a compact icon strip and require wrapping onto a second line when horizontal room runs short.</summary>
    internal static bool NeedsEndsWrap(IVisualComponent[] trailing)
    {
        var compactCount = 0;

        for (var i = 0; i < trailing.Length; i++)
        {
            var count = CountCompactEnd(trailing[i]);

            if (count < 0)
                return true;

            compactCount += count;

            if (compactCount > MaxCompactTrailingControls)
                return true;
        }

        return false;
    }

    private const int MaxCompactTrailingControls = 3;

    private static int CountCompactEnd(IVisualComponent component)
    {
        switch (component)
        {
            case IButtonComponent button:
                return ShowsWords(button) ? -1 : 1;
            case ISwitcherComponent switcher:
                return switcher.Variant == UISwitcherVariant.Field || PresetBindings.Binds(switcher, ISwitcherComponent.VariantProperty) ? -1 : 1;
            case SwitchComponent toggle:
                return toggle.Title is not null || PresetBindings.Binds(toggle, ITextBaseComponent.TitleProperty) ? -1 : 1;
            case CheckboxComponent checkbox:
                return checkbox.Title is not null || PresetBindings.Binds(checkbox, ITextBaseComponent.TitleProperty) ? -1 : 1;
            case IconComponent:
                return 1;
            case FlyoutComponent { Anchor: { } anchor }:
                return CountCompactEnd(anchor);
            case IContainerComponent container:
                var total = 0;

                foreach (IVisualComponent child in container.Children)
                {
                    var count = CountCompactEnd(child);

                    if (count < 0)
                        return -1;

                    total += count;
                }

                return total;
            default:
                return -1;
        }
    }

    /// <summary>Whether a button shows words — a title written or bound — rather than only an icon.</summary>
    internal static bool ShowsWords(IButtonComponent button)
        => button.Title is not null || PresetBindings.Binds(button, ITextBaseComponent.TitleProperty);

    // Half of an icon button's 32 px less its 18 px glyph: from md, the name's gap after the leading action's glyph.
    private const double LeadingGlyphInset = 7;

    /// <summary>The page's name in the background's ink, written out or bound.</summary>
    private static TextComponent HeaderTitle(BandWords words)
    {
        TextComponent text = new TextComponent().SetHeadingLevel(1).SetTitleColor(UIThemeColor.OnBackground);

        // A bound name is the thing's own (a note's, a person's), never a key that happens to match it.
        return words.TitlePath is null ? text.SetTitle(words.Title) : text.BindTitle(words.TitlePath, words.Scope).AsContent(ITextBaseComponent.TitleProperty);
    }

    /// <summary>The muted line under the name, at most <paramref name="lines"/> lines, where <paramref name="visibility"/> shows it.</summary>
    private static ParagraphComponent HeaderLine(BandWords words, int lines, UIResponsive<UIVisibility> visibility)
    {
        ParagraphComponent description = new ParagraphComponent()
            .SetMaxLines(lines)
            .SetDescriptionType(UITextAppearance.Body)
            .SetDescriptionColor(UIThemeColor.Muted)
            .SetVisibility(visibility);

        // A bound line is the thing's own too (a note's status), as its name is: data, drawn as written rather than read as markup.
        return words.DescriptionPath is null ? description.SetDescription(words.Description) : description.BindDescription(words.DescriptionPath, words.Scope).SetDescriptionPlain(true).AsContent(ITextComponent.DescriptionProperty);
    }

    // Air between quiet icon buttons, matching @ui-list-entry-gap so adjacent pressed and hovered grounds never merge into one block.
    internal const double QuietGlyphSpacing = 2;

    /// <summary>Whether <paramref name="component"/> is a borderless icon button, page switcher or flyout whose box carries a transparent glyph inset.</summary>
    internal static bool IsQuietGlyph(IVisualComponent component)
        => component switch
        {
            IButtonComponent button => (button.Variant ?? UIButtonVariant.Surface) is UIButtonVariant.Ghost or UIButtonVariant.Link
                && !ShowsWords(button)
                && (button.Icon is not null || PresetBindings.Binds(button, ITextBaseComponent.IconProperty)),
            ISwitcherComponent switcher => switcher.Variant != UISwitcherVariant.Field
                && (switcher.ButtonVariant ?? UIButtonVariant.Ghost) is UIButtonVariant.Ghost or UIButtonVariant.Link,
            SelectComponent { Variant: UISelectVariant.Quiet } select => select.TitlePlacement == UIInputTitlePlacement.Inside
                || (select.Title is null && !PresetBindings.Binds(select, ITextBaseComponent.TitleProperty)),
            FlyoutComponent { Anchor: { } anchor } => IsQuietGlyph(anchor),
            _ => false
        };

    /// <summary>
    /// The band with a name and a line the controller holds — a note's name, its status — bound at <paramref name="titlePath"/> and
    /// <paramref name="descriptionPath"/> as the thing's own words, drawn as written, led by <paramref name="leading"/> where one is
    /// given.
    /// </summary>
    public static ContainerComponent BoundHeader<TSource>(IVisualComponent? leading, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath = null, params IVisualComponent[] trailing)
        => BoundHeader(leading, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), UIBindingScope.Root, trailing);

    /// <summary>The band with a name and a line bound at <paramref name="titlePath"/> and <paramref name="descriptionPath"/> in <paramref name="scope"/>.</summary>
    public static ContainerComponent BoundHeader<TSource>(IVisualComponent? leading, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, UIBindingScope scope, params IVisualComponent[] trailing)
        => BoundHeader(leading, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), scope, trailing);

    /// <summary>The band with a name and a line the controller holds, bound at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static ContainerComponent BoundHeader(IVisualComponent? leading, string titlePath, string? descriptionPath = null, params IVisualComponent[] trailing)
        => BoundHeader(leading, titlePath, descriptionPath, UIBindingScope.Root, trailing);

    /// <summary>Builds a page header band with its title and optional description bound as plain content in <paramref name="scope"/>.</summary>
    public static ContainerComponent BoundHeader(IVisualComponent? leading, string titlePath, string? descriptionPath, UIBindingScope scope, params IVisualComponent[] trailing)
        => Header(leading, BandWords.Bound(titlePath, descriptionPath, scope), trailing);

    /// <summary>Builds a header band at <paramref name="size"/> (<see cref="UIHeaderSize.Page"/>, <see cref="UIHeaderSize.Pane"/> or <see cref="UIHeaderSize.Strip"/>).</summary>
    /// <remarks>
    /// <see cref="UIHeaderSize.Pane"/> renders a single-line subtitle with inline muted caption and trailing actions; <see cref="UIHeaderSize.Strip"/>
    /// renders an overline panel caption inset by 8 px with small default button sizes.
    /// </remarks>
    public static ContainerComponent Header(UIHeaderSize size, IVisualComponent? leading, UIPhrase title, UIPhrase? description = null, params IVisualComponent[] trailing)
    {
        PresetWords.Require(title);
        PresetWords.RequireIfGiven(description);

        BandWords words = new(title, description, null, null);

        return size == UIHeaderSize.Page ? Header(leading, words, trailing) : PaneHeader(leading, words, size == UIHeaderSize.Strip, trailing);
    }

    /// <summary>The pane's title row, or a panel's caption where <paramref name="strip"/>, its name and caption written out or bound.</summary>
    private static ContainerComponent PaneHeader(IVisualComponent? leading, BandWords words, bool strip, IVisualComponent[] trailing)
    {
        ArgumentNullException.ThrowIfNull(trailing);

        ContainerComponent header = new();

        // A list row's own inset: the caption stands over a list's words, and over a tree's chevrons, as an explorer's does.
        if (strip)
        {
            _ = header.SetPadding(UIThickness.All(StripInset, 0, 0, 0));
            SmallStripButtons(leading);

            foreach (IVisualComponent component in trailing)
                SmallStripButtons(component);
        }

        // Pane headers always wrap trailing controls intrinsically when horizontal room runs short; narrow tree/list strips keep compact
        // small icon strips strictly single-row while still wrapping worded buttons or fields.
        if (trailing.Length > 0 && (!strip || NeedsEndsWrap(trailing)))
        {
            StackPanelComponent far = new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetGlyphEdge(UIAlignment.End)
                .SetSpacing(Array.Exists(trailing, IsQuietGlyph) ? QuietGlyphSpacing : 8)
                .SetWrap(true)
                .SetHorizontalAlignment(UIAlignment.End)
                .SetVerticalAlignment(UIAlignment.Center)
                .AddChildren(trailing);

            if (trailing.Length == 1)
                _ = UILayout.FollowVisibility(far, trailing[0]);

            if (leading is null)
                return header.SetWrapEnds(true).AddChild(PaneWords(words, strip)).AddChild(far);

            ContainerComponent body = new ContainerComponent()
                .SetWrapEnds(true)
                .SetVerticalAlignment(UIAlignment.Center)
                .SetPlacement(2, 1, 23, 1)
                .AddChild(PaneWords(words, strip).SetMinHeight(UILayoutLength.Absolute(strip ? SmallControlHeight : ControlHeight)))
                .AddChild(far);

            return header
                .SetColumn(PaneLeadingColumn, UIGridUnit.Auto())
                .AddChild(PaneLeading(leading, UIAlignment.Start))
                .AddChild(body);
        }

        // The leading action and the far end as wide as they are, the name and its caption in the star columns between: the grid
        // gives the auto columns their whole width before the stars get any, so on a narrow strip the caption gives way — cut, its whole
        // words the tooltip — and never the last icon.
        _ = header
            .SetColumn(PaneLeadingColumn, UIGridUnit.Auto())
            .SetColumn(24, UIGridUnit.Auto());

        if (leading is not null)
            _ = header.AddChild(PaneLeading(leading));

        _ = header.AddChild(PaneWords(words, strip).SetPlacement(2, 1, 22, 1));

        if (trailing.Length == 0)
            return header;

        return header.AddChild(new StackPanelComponent()
            .SetOrientation(UIOrientation.Horizontal)
            .SetGlyphEdge(UIAlignment.End)
            .SetSpacing(Array.Exists(trailing, IsQuietGlyph) ? QuietGlyphSpacing : 8)
            .SetMargin(UIThickness.All(12, 0, 0, 0))
            .SetVerticalAlignment(UIAlignment.Center)
            .AddChildren(trailing)
            .SetPlacement(24, 1, 1, 1)
        );
    }

    /// <summary>
    /// A strip's buttons with no size said are small, a tree row's height — an icon button, a menu button, a switcher, one with words,
    /// and those in a row. A medium one hangs past the content's edge (#214) by more than a panel's 8 px padding and the 6 px a
    /// clipping layout leaves, so its wash and keyboard frame were cut; a small icon hangs 6, small words 8.
    /// </summary>
    private static void SmallStripButtons(IVisualComponent? component)
    {
        switch (component)
        {
            case ButtonComponent { Size: null } button when !PresetBindings.Binds(button, ButtonComponent.SizeProperty):
                _ = button.SetSize(UISize.Small);
                break;
            case SplitButtonComponent { Size: null } menu when !PresetBindings.Binds(menu, SplitButtonComponent.SizeProperty):
                _ = menu.SetSize(UISize.Small);
                break;
            case ThemeSwitcherComponent { Size: null } theme when !PresetBindings.Binds(theme, ISwitcherComponent.SizeProperty):
                _ = theme.SetSize(UISize.Small);
                break;
            case LanguageSwitcherComponent { Size: null } language when !PresetBindings.Binds(language, ISwitcherComponent.SizeProperty):
                _ = language.SetSize(UISize.Small);
                break;
            // A row at any width: one turning across at md holds the strip's buttons there too.
            case StackPanelComponent row when RunsAcrossAnywhere(row):
                foreach (IVisualComponent child in row.Children)
                    SmallStripButtons(child);

                break;
            default:
                break;
        }
    }

    private static bool RunsAcrossAnywhere(StackPanelComponent panel)
    {
        for (UIResponsiveTier tier = UIResponsiveTier.Base; tier <= UIResponsiveTier.Xxl; tier++)
        {
            if (panel.Orientation?.Resolve(tier) == UIOrientation.Horizontal)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The name and its caption, each as wide as it is, so a short name keeps its caption beside it rather than across the row;
    /// neither has a floor, so a long one is cut rather than pushing past its room.
    /// </summary>
    private static ContainerComponent PaneWords(BandWords words, bool strip)
    {
        ContainerComponent row = new ContainerComponent()
            .SetColumn(1, UIGridUnit.Auto(min: 0))
            .SetColumn(2, UIGridUnit.Auto(min: 0))
            .SetVerticalAlignment(UIAlignment.Center);

        TextComponent name = new TextComponent()
            .SetVerticalAlignment(UIAlignment.Center)
            .SetPlacement(1, 1, 1, 1);

        _ = strip ? name.AsOverline().Muted() : name.AsSubtitle().SetTitleColor(UIThemeColor.OnBackground);

        // A bound name is the thing's own (a person's, a note's), never a key that happens to match it.
        _ = row.AddChild(words.TitlePath is null
            ? name.SetTitle(words.Title).SetTooltip(words.Title)
            : name.BindTitle(words.TitlePath, words.Scope).BindTooltip(words.TitlePath, words.Scope).SetTooltipPlain(true).AsContent(ITextBaseComponent.TitleProperty, ITooltipComponent.TooltipProperty)
        );

        if (!words.HasDescription)
            return row;

        TextComponent caption = new TextComponent()
            .AsCaption()
            .Muted()
            .SetMargin(UIThickness.All(8, 0, 0, 0))
            .SetVerticalAlignment(UIAlignment.Center)
            .SetPlacement(2, 1, 1, 1);

        return row.AddChild(words.DescriptionPath is null ? caption.SetTitle(words.Description) : caption.BindTitle(words.DescriptionPath, words.Scope).AsContent(ITextBaseComponent.TitleProperty));
    }

    /// <summary>
    /// The leading action's cell, the 8 px before the name its own. It is shown as the action is — <c>Back().ShownBelow(Md)</c>,
    /// a bound visibility — so where the action is hidden its gap goes with it and the name stands on the pane's edge.
    /// </summary>
    private static StackPanelComponent PaneLeading(IVisualComponent leading, UIAlignment alignment = UIAlignment.Center)
    {
        StackPanelComponent cell = new StackPanelComponent()
            .SetOrientation(UIOrientation.Horizontal)
            .SetGlyphEdge(UIAlignment.Start)
            .SetMargin(UIThickness.All(0, 0, 8, 0))
            .SetVerticalAlignment(alignment)
            .AddChild(leading)
            .SetPlacement(PaneLeadingColumn, 1, 1, 1);

        return UILayout.FollowVisibility(cell, leading);
    }

    private const int PaneLeadingColumn = 1;
    private const double SmallControlHeight = 24;
    private const double ControlHeight = 32;

    // A list row's inset; over a tree the caption stands on the chevrons, not the words after them.
    private const double StripInset = 8;

    /// <summary>
    /// The band at <paramref name="size"/>, its name and line the controller holds, bound at <paramref name="titlePath"/> and
    /// <paramref name="descriptionPath"/>: on a pane or a strip, the name bound as the thing's own words and the line as a caption
    /// beside it.
    /// </summary>
    public static ContainerComponent BoundHeader<TSource>(UIHeaderSize size, IVisualComponent? leading, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath = null, params IVisualComponent[] trailing)
        => BoundHeader(size, leading, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), UIBindingScope.Root, trailing);

    /// <summary>The band at <paramref name="size"/>, its paths read in <paramref name="scope"/>.</summary>
    public static ContainerComponent BoundHeader<TSource>(UIHeaderSize size, IVisualComponent? leading, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, UIBindingScope scope, params IVisualComponent[] trailing)
        => BoundHeader(size, leading, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), scope, trailing);

    /// <summary>The band at <paramref name="size"/>, its name and line bound at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static ContainerComponent BoundHeader(UIHeaderSize size, IVisualComponent? leading, string titlePath, string? descriptionPath = null, params IVisualComponent[] trailing)
        => BoundHeader(size, leading, titlePath, descriptionPath, UIBindingScope.Root, trailing);

    /// <summary>Builds a header band at <paramref name="size"/> with its title and optional description bound as plain content in <paramref name="scope"/>.</summary>
    public static ContainerComponent BoundHeader(UIHeaderSize size, IVisualComponent? leading, string titlePath, string? descriptionPath, UIBindingScope scope, params IVisualComponent[] trailing)
    {
        BandWords words = BandWords.Bound(titlePath, descriptionPath, scope);

        return size == UIHeaderSize.Page ? Header(leading, words, trailing) : PaneHeader(leading, words, size == UIHeaderSize.Strip, trailing);
    }

    /// <summary>
    /// A message laid across the top of the page's content (<see cref="UIMessage"/>): edge to edge, square, a rule under it, its
    /// mark in line with the header's name. The content's first child, outside any padding of its own, it scrolls with the page; in
    /// the header region of a view whose header is sticky it stays, beside the drawer toggle on a phone.
    /// </summary>
    public static SurfaceComponent Banner(SurfaceComponent message)
    {
        ArgumentNullException.ThrowIfNull(message);

        UIThickness padding = message.Padding?.Base ?? UIThickness.Uniform(12);

        return message
            .SetBorderRadius(UICornerRadius.Uniform(0))
            .SetBorderThickness(UIThickness.All(0, 0, 0, 1))
            .SetHorizontalAlignment(UIAlignment.Stretch)
            .SetPadding(UIThickness.All(24, padding.Top, Math.Max(padding.Right, 16), padding.Bottom));
    }

    /// <summary>
    /// A titled part of a page: the heading, a muted line under it when there is one, and the content below with air between.
    /// </summary>
    public static StackPanelComponent Section(UIPhrase title, UIPhrase? description, params IVisualComponent[] content)
    {
        PresetWords.Require(title);
        PresetWords.RequireIfGiven(description);

        return Section(HeadingWords(UIText.Title(title), description is null ? null : UIText.Note(description)), content);
    }

    /// <summary>Builds a titled page section under a custom <paramref name="heading"/> component (such as <see cref="Heading(UIPhrase, UIPhrase, IVisualComponent[])"/>).</summary>
    public static StackPanelComponent Section(IVisualComponent heading, params IVisualComponent[] content)
    {
        ArgumentNullException.ThrowIfNull(heading);
        ArgumentNullException.ThrowIfNull(content);

        return UILayout.Stack(12).AddChild(heading).AddChildren(content);
    }

    /// <summary>Builds a titled page section whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static StackPanelComponent BoundSection<TSource>(Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, params IVisualComponent[] content)
        => BoundSection(PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), UIBindingScope.Root, content);

    /// <summary>Builds a titled page section whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static StackPanelComponent BoundSection<TSource>(Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, UIBindingScope scope, params IVisualComponent[] content)
        => BoundSection(PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), scope, content);

    /// <summary>Builds a titled page section whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static StackPanelComponent BoundSection(string titlePath, string? descriptionPath, params IVisualComponent[] content)
        => BoundSection(titlePath, descriptionPath, UIBindingScope.Root, content);

    /// <summary>Builds a titled page section whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static StackPanelComponent BoundSection(string titlePath, string? descriptionPath, UIBindingScope scope, params IVisualComponent[] content)
    {
        (TextComponent title, ParagraphComponent? note) = BoundHeadingWords(titlePath, descriptionPath, scope);

        return Section(HeadingWords(title, note), content);
    }

    /// <summary>The title over its muted line, a section's heading.</summary>
    private static StackPanelComponent HeadingWords(TextComponent title, ParagraphComponent? note)
    {
        // The heading and its note sit closer to each other than to the content: two stacks, not one spacing. A heading is prose, so on
        // a phone a long one wraps rather than losing its end.
        StackPanelComponent heading = UILayout.Stack(2).AddChild(title.SetHeadingLevel(title.HeadingLevel ?? 2).SetTitleWrap(true));

        return note is null ? heading : heading.AddChild(note);
    }

    /// <summary>A section's title and its muted line bound at the paths given, both the controller's own words, drawn as written.</summary>
    private static (TextComponent Title, ParagraphComponent? Note) BoundHeadingWords(string titlePath, string? descriptionPath, UIBindingScope scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titlePath);

        TextComponent title = new TextComponent().AsTitle().BindTitle(titlePath, scope).AsContent(ITextBaseComponent.TitleProperty);

        if (descriptionPath is null)
            return (title, null);

        ArgumentException.ThrowIfNullOrWhiteSpace(descriptionPath);

        return (
            title,
            new ParagraphComponent()
            .SetDescriptionType(UITextAppearance.Caption)
            .Muted()
            .BindDescription(descriptionPath, scope)
            .SetDescriptionPlain(true)
                .AsContent(ITextComponent.DescriptionProperty)
        );
    }

    /// <summary>
    /// A section's heading with things at its far end — the source of a sample, the "+" that adds to the list under it — the title
    /// taking the rest of the row and the far end on its line, the muted line under both (<see cref="UILayout.Ends(IVisualComponent, IVisualComponent[])"/>).
    /// </summary>
    public static ContainerComponent Heading(UIPhrase title, UIPhrase? description = null, params IVisualComponent[] trailing)
    {
        PresetWords.Require(title);
        PresetWords.RequireIfGiven(description);

        return Heading(UIText.Title(title), description is null ? null : UIText.Note(description), trailing);
    }

    /// <summary>Builds a section heading row pairing a custom <paramref name="heading"/> component with <paramref name="trailing"/> actions.</summary>
    public static ContainerComponent Heading(IVisualComponent heading, params IVisualComponent[] trailing)
    {
        ArgumentNullException.ThrowIfNull(heading);

        return UILayout.Ends(heading, trailing);
    }

    /// <summary>Builds a section heading row whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static ContainerComponent BoundHeading<TSource>(Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath = null, params IVisualComponent[] trailing)
        => BoundHeading(PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), UIBindingScope.Root, trailing);

    /// <summary>Builds a section heading row whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static ContainerComponent BoundHeading<TSource>(Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, UIBindingScope scope, params IVisualComponent[] trailing)
        => BoundHeading(PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), scope, trailing);

    /// <summary>Builds a section heading row whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static ContainerComponent BoundHeading(string titlePath, string? descriptionPath = null, params IVisualComponent[] trailing)
        => BoundHeading(titlePath, descriptionPath, UIBindingScope.Root, trailing);

    /// <summary>Builds a section heading row whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static ContainerComponent BoundHeading(string titlePath, string? descriptionPath, UIBindingScope scope, params IVisualComponent[] trailing)
    {
        (TextComponent title, ParagraphComponent? note) = BoundHeadingWords(titlePath, descriptionPath, scope);

        return Heading(title, note, trailing);
    }

    /// <summary>
    /// The title in the start, its line under the title and the far end both, the far end on the title's first line: centred on the
    /// title and its line together it stood beside the line, and on a wrapped title's lines between them.
    /// </summary>
    private static ContainerComponent Heading(TextComponent title, ParagraphComponent? note, IVisualComponent[] trailing)
    {
        ArgumentNullException.ThrowIfNull(trailing);

        return UILayout.Ends(title.SetHeadingLevel(title.HeadingLevel ?? 2).SetTitleWrap(true), note, trailing, titleLine: true);
    }

    /// <summary>Builds a quiet collapsible expander section with a caption header over stacked <paramref name="content"/>.</summary>
    public static ExpanderComponent Fold(UIPhrase? title, bool expanded, params IVisualComponent[] content)
    {
        PresetWords.RequireIfGiven(title);

        return Fold(header =>
        {
            if (title is not null)
                _ = header.SetTitle(title);
        }, expanded, content);
    }

    /// <summary>Builds a quiet collapsible expander section whose header title is bound as content at <paramref name="titlePath"/>.</summary>
    public static ExpanderComponent BoundFold<TSource>(Expression<Func<TSource, object?>> titlePath, bool expanded, params IVisualComponent[] content)
        => BoundFold(PresetBindings.Path(titlePath), UIBindingScope.Root, expanded, content);

    /// <summary>Builds a quiet collapsible expander section whose header title is bound as content in <paramref name="scope"/>.</summary>
    public static ExpanderComponent BoundFold<TSource>(Expression<Func<TSource, object?>> titlePath, UIBindingScope scope, bool expanded, params IVisualComponent[] content)
        => BoundFold(PresetBindings.Path(titlePath), scope, expanded, content);

    /// <summary>Builds a quiet collapsible expander section whose header title is bound as content at <paramref name="titlePath"/>.</summary>
    public static ExpanderComponent BoundFold(string titlePath, bool expanded, params IVisualComponent[] content)
        => BoundFold(titlePath, UIBindingScope.Root, expanded, content);

    /// <summary>Builds a quiet collapsible expander section whose header title is bound as content in <paramref name="scope"/>.</summary>
    public static ExpanderComponent BoundFold(string titlePath, UIBindingScope scope, bool expanded, params IVisualComponent[] content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titlePath);

        return Fold(header => header.BindTitle(titlePath, scope).AsContent(ITextBaseComponent.TitleProperty), expanded, content);
    }

    /// <summary>The quiet expander, its name a caption the words are written into, over the content in a stack.</summary>
    private static ExpanderComponent Fold(Action<ExpanderHeaderRegion> words, bool expanded, IVisualComponent[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        ExpanderComponent fold = new ExpanderComponent()
            .SetVariant(UIExpanderVariant.Quiet)
            // A caption rather than a title: between two fields or in a narrow panel, a heading would make it a part of its own.
            .ConfigureDefaultHeader(header => words(header.AsCaption()))
            .SetContent(UILayout.Stack(10, content));

        return expanded ? fold.SetExpanded() : fold.SetCollapsed();
    }

    /// <summary>
    /// A thing under its label: the overline over a sample, a value, a control that has no title of its own. The label keeps one line
    /// unless <paramref name="wrap"/>, for a label that is a sentence. Beside captioned fields in a row, the label is the thing's caption.
    /// </summary>
    public static StackPanelComponent Labelled(UIPhrase label, IVisualComponent content, bool wrap = false)
    {
        PresetWords.Require(label);

        // A control that has no title of its own is named by the label over it; an author's own name, said at the component, wins.
        if (content is IAccessibleNameComponent named && IsUnnamed(named))
            named.AccessibleName = label;

        return Labelled(UIText.Label(label), content, wrap);
    }

    /// <summary>Places an overline label bound as content at <paramref name="labelPath"/> above <paramref name="content"/>.</summary>
    public static StackPanelComponent BoundLabelled<TSource>(Expression<Func<TSource, object?>> labelPath, IVisualComponent content, bool wrap = false)
        => BoundLabelled(PresetBindings.Path(labelPath), UIBindingScope.Root, content, wrap);

    /// <summary>Places an overline label bound as content in <paramref name="scope"/> above <paramref name="content"/>.</summary>
    public static StackPanelComponent BoundLabelled<TSource>(Expression<Func<TSource, object?>> labelPath, UIBindingScope scope, IVisualComponent content, bool wrap = false)
        => BoundLabelled(PresetBindings.Path(labelPath), scope, content, wrap);

    /// <summary>Places an overline label bound as content at <paramref name="labelPath"/> above <paramref name="content"/>.</summary>
    public static StackPanelComponent BoundLabelled(string labelPath, IVisualComponent content, bool wrap = false)
        => BoundLabelled(labelPath, UIBindingScope.Root, content, wrap);

    /// <summary>Places an overline label bound as content in <paramref name="scope"/> above <paramref name="content"/>.</summary>
    public static StackPanelComponent BoundLabelled(string labelPath, UIBindingScope scope, IVisualComponent content, bool wrap = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(labelPath);

        // The name follows the label the controller holds, as the static one follows the label said here.
        if (content is IAccessibleNameComponent and IPropertyBindingComponent named && IsUnnamed((IAccessibleNameComponent)content))
            _ = named.BindProperty(IAccessibleNameComponent.AccessibleNameProperty, labelPath, scope);

        return Labelled(new TextComponent().AsOverline().Muted().BindTitle(labelPath, scope).AsContent(ITextBaseComponent.TitleProperty), content, wrap);
    }

    /// <summary>Whether <paramref name="content"/> has neither a visible name of its own nor an <c>AccessibleName</c>, written or bound.</summary>
    private static bool IsUnnamed(IAccessibleNameComponent content)
        => content.AccessibleName is null
            && !PresetBindings.Binds(content, IAccessibleNameComponent.AccessibleNameProperty)
            && content is not ITextBaseComponent { Title: not null }
            && content is not SpinnerComponent { Title: not null }
            && content is not FileTileComponent { FileName: not null }
            && !PresetBindings.Binds(content, ITextBaseComponent.TitleProperty)
            && !PresetBindings.Binds(content, FileTileComponent.FileNameProperty);

    private static StackPanelComponent Labelled(TextComponent overline, IVisualComponent content, bool wrap)
    {
        ArgumentNullException.ThrowIfNull(content);

        // The label in a field's caption row and the input root's gap after it, so beside captioned fields its content stands level with
        // their boxes whatever lines the theme gives the overline and the caption (FirstChildAsCaption).
        return new StackPanelComponent()
            .SetOrientation(UIOrientation.Vertical)
            .SetVerticalAlignment(UIAlignment.Start)
            .SetFirstChildAsCaption(true)
            .SetSpacing(2)
            .AddChild(wrap ? overline.SetTitleWrap(true) : overline)
            .AddChild(content);
    }

    /// <summary>Builds a centered empty-state placeholder with an optional <paramref name="icon"/>, <paramref name="title"/>, <paramref name="description"/> and <paramref name="actions"/>.</summary>
    public static ContainerComponent Empty(string? icon, UIPhrase title, UIPhrase? description = null, params IVisualComponent[] actions)
    {
        PresetWords.Require(title);
        PresetWords.RequireIfGiven(description);

        DefaultEmptyTemplate words = new DefaultEmptyTemplate().SetTitle(title);

        return Empty(icon, description is null ? words : words.SetDescription(description), actions);
    }

    /// <summary>Builds a centered empty-state placeholder whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static ContainerComponent BoundEmpty<TSource>(string? icon, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath = null, params IVisualComponent[] actions)
        => BoundEmpty(icon, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), UIBindingScope.Root, actions);

    /// <summary>Builds a centered empty-state placeholder whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static ContainerComponent BoundEmpty<TSource>(string? icon, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, UIBindingScope scope, params IVisualComponent[] actions)
        => BoundEmpty(icon, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), scope, actions);

    /// <summary>Builds a centered empty-state placeholder whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static ContainerComponent BoundEmpty(string? icon, string titlePath, string? descriptionPath = null, params IVisualComponent[] actions)
        => BoundEmpty(icon, titlePath, descriptionPath, UIBindingScope.Root, actions);

    /// <summary>Builds a centered empty-state placeholder whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static ContainerComponent BoundEmpty(string? icon, string titlePath, string? descriptionPath, UIBindingScope scope, params IVisualComponent[] actions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titlePath);

        DefaultEmptyTemplate words = new DefaultEmptyTemplate().BindTitle(titlePath, scope).AsContent(ITextBaseComponent.TitleProperty);

        if (descriptionPath is null)
            return Empty(icon, words, actions);

        ArgumentException.ThrowIfNullOrWhiteSpace(descriptionPath);

        return Empty(icon, words.BindDescription(descriptionPath, scope).SetDescriptionPlain(true).AsContent(ITextComponent.DescriptionProperty), actions);
    }

    /// <summary>The words with their mark where one is given, the ways on under them, the block in the middle of its room.</summary>
    private static ContainerComponent Empty(string? icon, DefaultEmptyTemplate words, IVisualComponent[] actions)
    {
        ArgumentNullException.ThrowIfNull(actions);

        // Beside a glyph the words keep the start, as the list's own state draws them; with none, they centre as the ways on under them
        // do, one axis for the whole block (a short title left of a longer line stood off its own button).
        if (icon is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(icon);
            _ = words.SetIcon(icon);
        }
        else
        {
            _ = words.SetTextAlignment(UITextAlignment.Center);
        }

        StackPanelComponent block = new StackPanelComponent()
            .SetOrientation(UIOrientation.Vertical)
            .SetSpacing(12)
            .SetHorizontalAlignment(UIAlignment.Center)
            .SetVerticalAlignment(UIAlignment.Center)
            .AddChild(words.SetWrapMode(UITextWrapMode.Wrap));

        // A row centred under the words, each way on as wide as it is: down the block's column a button stretched to the words' width.
        if (actions.Length > 0)
        {
            _ = block.AddChild(new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetHorizontalAlignment(UIAlignment.Center)
                .SetSpacing(8)
                .SetWrap(true)
                .AddChildren(actions)
            );
        }

        // A grid as tall as its room, so the block can stand in the middle of a pane rather than at its top; a room shorter than the
        // block keeps its top in view, the stylesheet's centre being safe (runtime.less).
        return new ContainerComponent()
            .SetHeight(UILayoutLength.Fill())
            .AddChild(block.SetPlacement(1, 1, 24, 1));
    }

    /// <summary>Builds a raised outcome surface replacing a completed form, with an icon in <paramref name="tone"/>, <paramref name="title"/> and trailing <paramref name="actions"/>.</summary>
    public static SurfaceComponent Outcome(string? icon, UIColorStyle tone, UIPhrase title, params IVisualComponent[] actions)
    {
        PresetWords.Require(title);

        return Outcome(icon, tone, new TextComponent().SetTitle(title), null, actions);
    }

    /// <summary>Builds a raised outcome surface in <paramref name="tone"/> with <paramref name="title"/>, an optional <paramref name="description"/> and trailing <paramref name="actions"/>.</summary>
    public static SurfaceComponent Outcome(string? icon, UIColorStyle tone, UIPhrase title, UIPhrase? description, params IVisualComponent[] actions)
    {
        PresetWords.Require(title);
        PresetWords.RequireIfGiven(description);

        return Outcome(icon, tone, new TextComponent().SetTitle(title), description is null ? null : new ParagraphComponent().SetDescription(description), actions);
    }

    /// <summary>Builds a raised outcome surface in <paramref name="tone"/> with <paramref name="title"/>, a custom <paramref name="description"/> paragraph and trailing <paramref name="actions"/>.</summary>
    public static SurfaceComponent Outcome(string? icon, UIColorStyle tone, UIPhrase title, ParagraphComponent? description, params IVisualComponent[] actions)
    {
        PresetWords.Require(title);

        return Outcome(icon, tone, new TextComponent().SetTitle(title), description, actions);
    }

    /// <summary>Builds a raised outcome surface whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static SurfaceComponent BoundOutcome<TSource>(string? icon, UIColorStyle tone, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, params IVisualComponent[] actions)
        => BoundOutcome(icon, tone, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), UIBindingScope.Root, actions);

    /// <summary>Builds a raised outcome surface whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static SurfaceComponent BoundOutcome<TSource>(string? icon, UIColorStyle tone, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, UIBindingScope scope, params IVisualComponent[] actions)
        => BoundOutcome(icon, tone, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), scope, actions);

    /// <summary>Builds a raised outcome surface whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static SurfaceComponent BoundOutcome(string? icon, UIColorStyle tone, string titlePath, string? descriptionPath, params IVisualComponent[] actions)
        => BoundOutcome(icon, tone, titlePath, descriptionPath, UIBindingScope.Root, actions);

    /// <summary>Builds a raised outcome surface whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static SurfaceComponent BoundOutcome(string? icon, UIColorStyle tone, string titlePath, string? descriptionPath, UIBindingScope scope, params IVisualComponent[] actions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titlePath);

        if (descriptionPath is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(descriptionPath);

        TextComponent title = new TextComponent().BindTitle(titlePath, scope).AsContent(ITextBaseComponent.TitleProperty);
        ParagraphComponent? description = descriptionPath is null ? null : new ParagraphComponent().BindDescription(descriptionPath, scope).SetDescriptionPlain(true).AsContent(ITextComponent.DescriptionProperty);

        return Outcome(icon, tone, title, description, actions);
    }

    /// <summary>The raised panel round the mark and the title, the line in the note's role and the ways on at its far end.</summary>
    private static SurfaceComponent Outcome(string? icon, UIColorStyle tone, TextComponent title, ParagraphComponent? description, IVisualComponent[] actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        UIMessage.RequireTone(tone);

        if (icon is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(icon);

        // The line keeps close under the title, as one text's two lines do; the room is between the words and the ways on.
        StackPanelComponent words = UILayout.Stack(8, title
            .SetIcon(icon ?? UIMessage.GlyphOf(tone))
            .SetIconColor(UIThemeColor.FromStyle(tone))
            .AsTitle()
            .SetTitleWrap(true)
        );

        if (description is not null)
            _ = words.AddChild(description.SetDescriptionType(UITextAppearance.Caption).Muted());

        StackPanelComponent content = UILayout.Stack(16, words);

        if (actions.Length > 0)
        {
            // A form's foot, as UIButtons.Pair lays it: at the far edge, the last wrapping under the rest there on a phone.
            _ = content.AddChild(new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetHorizontalAlignment(UIAlignment.End)
                .SetSpacing(8)
                .SetWrap(true)
                .AddChildren(actions)
            );
        }

        // Read out as it replaces the form, as a message shown later is.
        return new SurfaceComponent()
            .SetSurface(UISurfaceStyle.Surface)
            .SetPadding(UIThickness.Uniform(24))
            .SetLiveRegion(tone.IsUrgent() ? UILiveRegion.Alert : UILiveRegion.Status)
            .SetContent(content);
    }

    /// <summary>Builds a centered page-level status view (not found, forbidden, failed) in <paramref name="tone"/> with <paramref name="title"/>, optional <paramref name="description"/> and <paramref name="actions"/>.</summary>
    public static StatusComponent Status(string? icon, UIColorStyle tone, UIPhrase title, UIPhrase? description, params IVisualComponent[] actions)
    {
        PresetWords.Require(title);
        PresetWords.RequireIfGiven(description);

        return WithActions(new StatusComponent(StatusMark(icon, tone), tone, title, description), actions);
    }

    /// <summary>Builds a centered page-level status view whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static StatusComponent BoundStatus<TSource>(string? icon, UIColorStyle tone, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, params IVisualComponent[] actions)
        => BoundStatus(icon, tone, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), UIBindingScope.Root, actions);

    /// <summary>Builds a centered page-level status view whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static StatusComponent BoundStatus<TSource>(string? icon, UIColorStyle tone, Expression<Func<TSource, object?>> titlePath, Expression<Func<TSource, object?>>? descriptionPath, UIBindingScope scope, params IVisualComponent[] actions)
        => BoundStatus(icon, tone, PresetBindings.Path(titlePath), PresetBindings.PathOrNull(descriptionPath), scope, actions);

    /// <summary>Builds a centered page-level status view whose title and optional description are bound as plain content at <paramref name="titlePath"/> and <paramref name="descriptionPath"/>.</summary>
    public static StatusComponent BoundStatus(string? icon, UIColorStyle tone, string titlePath, string? descriptionPath, params IVisualComponent[] actions)
        => BoundStatus(icon, tone, titlePath, descriptionPath, UIBindingScope.Root, actions);

    /// <summary>Builds a centered page-level status view whose title and optional description are bound as plain content in <paramref name="scope"/>.</summary>
    public static StatusComponent BoundStatus(string? icon, UIColorStyle tone, string titlePath, string? descriptionPath, UIBindingScope scope, params IVisualComponent[] actions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titlePath);

        if (descriptionPath is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(descriptionPath);

        StatusComponent status = new(StatusMark(icon, tone), tone);

        _ = status.Words.BindTitle(titlePath, scope).AsContent(ITextBaseComponent.TitleProperty);

        if (descriptionPath is not null)
            _ = status.Words.BindDescription(descriptionPath, scope).SetDescriptionPlain(true).AsContent(ITextComponent.DescriptionProperty);

        return WithActions(status, actions);
    }

    /// <summary>The status's glyph: the one given, else the tone's own, of the tones a message has.</summary>
    private static string StatusMark(string? icon, UIColorStyle tone)
    {
        UIMessage.RequireTone(tone);

        if (icon is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(icon);

        return icon ?? UIMessage.GlyphOf(tone);
    }

    private static StatusComponent WithActions(StatusComponent status, IVisualComponent[] actions)
    {
        ArgumentNullException.ThrowIfNull(actions);

        foreach (IVisualComponent action in actions)
            _ = status.AddAction(action);

        return status;
    }

    /// <summary>
    /// A band across the content in the brand's faint tint, 16 px in and 12 down — the filters over a list, the question at an
    /// article's foot: one row of controls or words set apart from the page around it.
    /// </summary>
    public static SurfaceComponent Band(IVisualComponent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        return new SurfaceComponent()
            .SetSurface(UISurfaceStyle.Tinted)
            .SetPadding(UIThickness.All(16, 12, 16, 12))
            .SetContent(content);
    }

    /// <summary>
    /// The content kept to a column of <paramref name="width"/>, however wide the page — an article, a settings page, a form beside its
    /// summary — from the content's edge, or in the middle where <paramref name="centered"/>, where a header band over it stands too
    /// (<see cref="InColumn"/>).
    /// </summary>
    public static StackPanelComponent Column(UIColumnWidth width, IVisualComponent content, bool centered = false)
    {
        ArgumentNullException.ThrowIfNull(content);

        StackPanelComponent column = new StackPanelComponent()
            .SetOrientation(UIOrientation.Vertical)
            .SetMaxWidth(UILayoutLength.Absolute(Pixels(width)))
            .AddChild(content);

        return centered ? Centre(column) : column;
    }

    /// <summary>
    /// A header band over a column of <paramref name="width"/> (<see cref="Column"/> centred): the column's width with the band's own
    /// side padding outside it, in the middle, so the band's words stand over the column's edge at every width.
    /// </summary>
    /// <remarks>
    /// The header region and the content share an axis only where the sides do not stand beside one and not the other (full-height
    /// sides, or no pinned side), and the content region keeps its scrollbar's gutter, which the header does not.
    /// </remarks>
    public static StackPanelComponent InColumn(this ContainerComponent band, UIColumnWidth width)
    {
        ArgumentNullException.ThrowIfNull(band);

        return Centre(Within(band, Pixels(width), UIResponsiveTier.Base));
    }

    /// <summary>
    /// <paramref name="band"/> no wider than <paramref name="pixels"/> and its own side padding at each width from <paramref name="from"/>,
    /// filling what it is given up to that; as wide as it is given below it.
    /// </summary>
    internal static T Within<T>(T band, double pixels, UIResponsiveTier from)
        where T : ContainerComponent<T>, IUIComponentDefinition
    {
        UIResponsive<UIThickness> padding = band.Padding ?? UIThickness.Uniform(0);

        UILayoutLength? At(UIResponsiveTier tier)
        {
            if (tier < from)
                return tier == UIResponsiveTier.Base ? UILayoutLength.Auto() : null;

            // The narrowest tier the width starts at reads the padding in force there; a wider one only where its own is written.
            UIThickness? side = tier == from ? padding.Resolve(tier) : padding.Get(tier);

            return side is UIThickness written ? UILayoutLength.Absolute(pixels + written.Left + written.Right) : null;
        }

        UIResponsive<UILayoutLength> max = new(At(UIResponsiveTier.Base) ?? UILayoutLength.Auto(), At(UIResponsiveTier.Sm), At(UIResponsiveTier.Md), At(UIResponsiveTier.Xl), At(UIResponsiveTier.Xxl));

        return band.SetWidth(UILayoutLength.Fill()).SetMaxWidth(max);
    }

    /// <summary>
    /// <paramref name="column"/> in the middle of a panel as wide as its room: a region's root is a flex column, where a child's own
    /// HorizontalAlignment moves nothing, so the panel round it does the centring.
    /// </summary>
    private static StackPanelComponent Centre<T>(T column)
        where T : VisualComponentBase<T>, IUIComponentDefinition
        => new StackPanelComponent()
            .SetOrientation(UIOrientation.Vertical)
            .AddChild(column.SetWidth(UILayoutLength.Fill()).SetHorizontalAlignment(UIAlignment.Center));

    /// <summary>A column's width in pixels: a form's, a text's, a page that should not run to a wide screen's edges.</summary>
    internal static double Pixels(UIColumnWidth width) => width switch
    {
        UIColumnWidth.Reading => 720,
        UIColumnWidth.Form => 440,
        UIColumnWidth.Wide => 1080,
        _ => throw new ArgumentOutOfRangeException(nameof(width), width, "A column is one of the widths UIColumnWidth names.")
    };

    /// <summary>
    /// A full-height side-drawer panel with a fixed header row (title, trailing actions, pin and close buttons), a scrolling body, and
    /// responsive width (<c>320 px</c> on phones, <c>380 px</c> from <c>Md</c>).
    /// </summary>
    public static ContainerComponent Drawer(UISide side, UIPhrase title, IVisualComponent body, params IVisualComponent[] actions)
        => Drawer(DefaultDrawerId(side), side, title, body, footer: null, pinnable: true, actions);

    /// <summary>
    /// A full-height side-drawer panel with a stable <paramref name="id"/> for persisted pinning, a fixed header row, a scrolling
    /// <paramref name="body"/>, and an optional fixed <paramref name="footer"/>.
    /// </summary>
    public static ContainerComponent Drawer(string id, UISide side, UIPhrase title, IVisualComponent body, IVisualComponent? footer = null, bool pinnable = true, params IVisualComponent[] actions)
    {
        PresetWords.Require(title);

        return Drawer(id, side, UIText.Subtitle(title).SetTooltip(title).SetTitleColor(UIThemeColor.OnBackground), subheader: null, body, footer, pinnable, actions);
    }

    /// <summary>
    /// A full-height side-drawer panel headed by a custom <paramref name="heading"/> component and optional <paramref name="subheader"/>
    /// row kept fixed above the scrolling <paramref name="body"/>.
    /// </summary>
    public static ContainerComponent Drawer(string id, UISide side, IVisualComponent heading, IVisualComponent? subheader, IVisualComponent body, IVisualComponent? footer = null, bool pinnable = true, params IVisualComponent[] actions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(heading);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(actions);

        foreach (IVisualComponent action in actions)
        {
            ArgumentNullException.ThrowIfNull(action);
            SmallStripButtons(action);
        }

        StackPanelComponent chrome = new StackPanelComponent()
            .SetOrientation(UIOrientation.Horizontal)
            .SetGlyphEdge(UIAlignment.End)
            .SetSpacing(QuietGlyphSpacing)
            .SetMargin(UIThickness.All(actions.Length > 0 && IsQuietGlyph(actions[^1]) ? QuietGlyphSpacing : 8, 0, 0, 0))
            .SetVerticalAlignment(UIAlignment.Center)
            .SetPlacement(24, 1, 1, 1);

        if (pinnable)
            _ = chrome.AddChild(UIIconButtons.Pin().SetPinsDrawer(side).SetSize(UISize.Small));

        _ = chrome.AddChild(UIIconButtons.Close().SetOpensDrawer(side).SetSize(UISize.Small));

        ContainerComponent bar = new ContainerComponent().SetColumn(24, UIGridUnit.Auto());

        if (actions.Length == 0)
        {
            _ = bar
                .AddChild(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Vertical)
                    .SetGlyphEdge(UIAlignment.Start)
                    .SetVerticalAlignment(UIAlignment.Center)
                    .AddChild(heading)
                    .SetPlacement(1, 1, 23, 1)
                )
                .AddChild(chrome);
        }
        else
        {
            ContainerComponent ends = UILayout.Ends(heading, actions).SetVerticalAlignment(UIAlignment.Center).SetPlacement(1, 1, 23, 1);
            _ = ((StackPanelComponent)ends.Children[0]).SetMinHeight(UILayoutLength.Absolute(SmallControlHeight));

            _ = bar
                .AddChild(ends)
                .AddChild(chrome.SetControlOnTextLine(UITextType.Title));
        }

        IVisualComponent head = subheader is null ? bar : UILayout.Stack(DrawerSpacing, bar, subheader);

        // The side padding and top/bottom of a drawer bar: header 8 px, footer 6 px around compact bands.
        ContainerComponent panel = new ContainerComponent(id)
            .SetRow(1, UIGridUnit.Auto())
            .AddRow(UIGridUnit.Star())
            .SetWidth(DrawerWidth)
            .SetMaxWidth(UILayoutLength.Fill())
            .SetHeight(UILayoutLength.Fill())
            .AddChild(new ContainerComponent()
                .SetPadding(UIThickness.All(DrawerPadding, DrawerHeaderPaddingY, DrawerPadding, DrawerHeaderPaddingY))
                .SetBorderThickness(UIThickness.All(0, 0, 0, 1))
                .SetBorderColor(UIThemeColor.Border)
                .AddChild(head)
                .SetPlacement(1, 1, 24, 1)
            )
            .AddChild(new ScrollContainerComponent()
                .SetHeight(UILayoutLength.Fill())
                .SetPadding(UIThickness.Uniform(DrawerPadding))
                .AddChild(body)
                .SetPlacement(1, 2, 24, 1)
            );

        return footer is null
            ? panel
            : panel
                .AddRow(UIGridUnit.Auto())
                .AddChild(new ContainerComponent()
                    .SetPadding(UIThickness.All(DrawerPadding, DrawerFooterPaddingY, DrawerPadding, DrawerFooterPaddingY))
                    .SetBorderThickness(UIThickness.All(0, 1, 0, 0))
                    .SetBorderColor(UIThemeColor.Border)
                    .AddChild(footer)
                    .SetPlacement(1, 3, 24, 1)
                );
    }

    /// <summary>
    /// A full-height side-drawer panel whose title is bound at <paramref name="titlePath"/> as content, with trailing actions, pin and close buttons.
    /// </summary>
    public static ContainerComponent BoundDrawer<TSource>(UISide side, Expression<Func<TSource, object?>> titlePath, IVisualComponent body, params IVisualComponent[] actions)
        => BoundDrawer(DefaultDrawerId(side), side, PresetBindings.Path(titlePath), body, footer: null, pinnable: true, actions);

    /// <summary>
    /// A full-height side-drawer panel whose title is bound at <paramref name="titlePath"/> as content, with trailing actions, pin and close buttons.
    /// </summary>
    public static ContainerComponent BoundDrawer(UISide side, string titlePath, IVisualComponent body, params IVisualComponent[] actions)
        => BoundDrawer(DefaultDrawerId(side), side, titlePath, body, footer: null, pinnable: true, actions);

    /// <summary>
    /// A full-height side-drawer panel with a stable <paramref name="id"/> and a title bound at <paramref name="titlePath"/> as content.
    /// </summary>
    public static ContainerComponent BoundDrawer<TSource>(string id, UISide side, Expression<Func<TSource, object?>> titlePath, IVisualComponent body, IVisualComponent? footer = null, bool pinnable = true, params IVisualComponent[] actions)
        => BoundDrawer(id, side, PresetBindings.Path(titlePath), body, footer, pinnable, actions);

    /// <summary>
    /// A full-height side-drawer panel with a stable <paramref name="id"/> and a title bound at <paramref name="titlePath"/> as content.
    /// </summary>
    public static ContainerComponent BoundDrawer(string id, UISide side, string titlePath, IVisualComponent body, IVisualComponent? footer = null, bool pinnable = true, params IVisualComponent[] actions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titlePath);

        TextComponent heading = new TextComponent()
            .BindTitle(titlePath)
            .BindTooltip(titlePath)
            .SetTooltipPlain(true)
            .AsContent(TextComponent.TitleProperty, ITooltipComponent.TooltipProperty)
            .AsSubtitle()
            .SetTitleColor(UIThemeColor.OnBackground);

        return Drawer(id, side, heading, subheader: null, body, footer, pinnable, actions);
    }

    private static string DefaultDrawerId(UISide side)
        => side == UISide.Right ? "drawer-right" : "drawer-left";

    private static readonly UIResponsive<UILayoutLength> DrawerWidth = UIResponsive<UILayoutLength>.Create(UILayoutLength.Absolute(320), md: UILayoutLength.Absolute(380));
    private const double DrawerPadding = 12;
    private const double DrawerHeaderPaddingY = 8;
    private const double DrawerFooterPaddingY = 6;
    private const double DrawerSpacing = 12;

    /// <summary>The words of a band — its name and description — written out as phrases, or bound at paths as the thing's own words.</summary>
    private readonly record struct BandWords(UIPhrase? Title, UIPhrase? Description, string? TitlePath, string? DescriptionPath, UIBindingScope Scope = UIBindingScope.Root)
    {
        public bool HasDescription => Description is not null || DescriptionPath is not null;

        public static BandWords Bound(string titlePath, string? descriptionPath, UIBindingScope scope)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(titlePath);

            if (descriptionPath is not null)
                ArgumentException.ThrowIfNullOrWhiteSpace(descriptionPath);

            return new BandWords(null, null, titlePath, descriptionPath, scope);
        }
    }
}
