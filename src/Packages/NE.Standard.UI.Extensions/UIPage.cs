using System;
using System.Linq.Expressions;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Extensions;

/// <summary>
/// The regions a page is made of: its header band, a titled section, a thing under its label, a band, a reading column, and the
/// states a page or a pane stands in — empty, or showing what came of a press.
/// </summary>
public static partial class UIPage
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
        => BoundDrawer(DefaultDrawerId(side), side, PresetBindings.Path(titlePath), UIBindingScope.Root, body, footer: null, pinnable: true, actions);

    /// <summary>
    /// A full-height side-drawer panel whose title is bound in <paramref name="scope"/> as content, with trailing actions, pin and close buttons.
    /// </summary>
    public static ContainerComponent BoundDrawer<TSource>(UISide side, Expression<Func<TSource, object?>> titlePath, UIBindingScope scope, IVisualComponent body, params IVisualComponent[] actions)
        => BoundDrawer(DefaultDrawerId(side), side, PresetBindings.Path(titlePath), scope, body, footer: null, pinnable: true, actions);

    /// <summary>
    /// A full-height side-drawer panel whose title is bound at <paramref name="titlePath"/> as content, with trailing actions, pin and close buttons.
    /// </summary>
    public static ContainerComponent BoundDrawer(UISide side, string titlePath, IVisualComponent body, params IVisualComponent[] actions)
        => BoundDrawer(DefaultDrawerId(side), side, titlePath, UIBindingScope.Root, body, footer: null, pinnable: true, actions);

    /// <summary>
    /// A full-height side-drawer panel whose title is bound in <paramref name="scope"/> as content, with trailing actions, pin and close buttons.
    /// </summary>
    public static ContainerComponent BoundDrawer(UISide side, string titlePath, UIBindingScope scope, IVisualComponent body, params IVisualComponent[] actions)
        => BoundDrawer(DefaultDrawerId(side), side, titlePath, scope, body, footer: null, pinnable: true, actions);

    /// <summary>
    /// A full-height side-drawer panel with a stable <paramref name="id"/> and a title bound at <paramref name="titlePath"/> as content.
    /// </summary>
    public static ContainerComponent BoundDrawer<TSource>(string id, UISide side, Expression<Func<TSource, object?>> titlePath, IVisualComponent body, IVisualComponent? footer = null, bool pinnable = true, params IVisualComponent[] actions)
        => BoundDrawer(id, side, PresetBindings.Path(titlePath), UIBindingScope.Root, body, footer, pinnable, actions);

    /// <summary>
    /// A full-height side-drawer panel with a stable <paramref name="id"/> and a title bound in <paramref name="scope"/> as content.
    /// </summary>
    public static ContainerComponent BoundDrawer<TSource>(string id, UISide side, Expression<Func<TSource, object?>> titlePath, UIBindingScope scope, IVisualComponent body, IVisualComponent? footer = null, bool pinnable = true, params IVisualComponent[] actions)
        => BoundDrawer(id, side, PresetBindings.Path(titlePath), scope, body, footer, pinnable, actions);

    /// <summary>
    /// A full-height side-drawer panel with a stable <paramref name="id"/> and a title bound at <paramref name="titlePath"/> as content.
    /// </summary>
    public static ContainerComponent BoundDrawer(string id, UISide side, string titlePath, IVisualComponent body, IVisualComponent? footer = null, bool pinnable = true, params IVisualComponent[] actions)
        => BoundDrawer(id, side, titlePath, UIBindingScope.Root, body, footer, pinnable, actions);

    /// <summary>
    /// A full-height side-drawer panel with a stable <paramref name="id"/> and a title bound in <paramref name="scope"/> as content.
    /// </summary>
    public static ContainerComponent BoundDrawer(string id, UISide side, string titlePath, UIBindingScope scope, IVisualComponent body, IVisualComponent? footer = null, bool pinnable = true, params IVisualComponent[] actions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titlePath);

        TextComponent heading = new TextComponent()
            .BindTitle(titlePath, scope)
            .BindTooltip(titlePath, scope)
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
