using System;
using System.Linq.Expressions;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Extensions;

public static partial class UIPage
{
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
}
