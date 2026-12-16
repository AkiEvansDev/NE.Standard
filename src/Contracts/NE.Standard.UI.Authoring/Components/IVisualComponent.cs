using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// Represents the base contract for visual UI components.
/// </summary>
public interface IVisualComponent : IBindableComponent
{
    /// <summary>
    /// Gets whether the component's id was authored rather than generated; only an authored id can find this
    /// component again later (e.g. across a navigation or in a test).
    /// </summary>
    bool HasAuthoredId { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="Visibility"/>.
    /// </summary>
    static UIProperty VisibilityProperty { get; } = new(nameof(Visibility));

    /// <summary>
    /// Gets the registered property key for <see cref="Enabled"/>.
    /// </summary>
    static UIProperty EnabledProperty { get; } = new(nameof(Enabled));

    /// <summary>
    /// Gets the registered property key for <see cref="Theme"/>.
    /// </summary>
    static UIProperty ThemeProperty { get; } = new(nameof(Theme));

    /// <summary>
    /// Gets the registered property key for <see cref="HorizontalAlignment"/>.
    /// </summary>
    static UIProperty HorizontalAlignmentProperty { get; } = new(nameof(HorizontalAlignment));

    /// <summary>
    /// Gets the registered property key for <see cref="VerticalAlignment"/>.
    /// </summary>
    static UIProperty VerticalAlignmentProperty { get; } = new(nameof(VerticalAlignment));

    /// <summary>
    /// Gets the registered property key for <see cref="Width"/>.
    /// </summary>
    static UIProperty WidthProperty { get; } = new(nameof(Width));

    /// <summary>
    /// Gets the registered property key for <see cref="MinWidth"/>.
    /// </summary>
    static UIProperty MinWidthProperty { get; } = new(nameof(MinWidth));

    /// <summary>
    /// Gets the registered property key for <see cref="MaxWidth"/>.
    /// </summary>
    static UIProperty MaxWidthProperty { get; } = new(nameof(MaxWidth));

    /// <summary>
    /// Gets the registered property key for <see cref="Height"/>.
    /// </summary>
    static UIProperty HeightProperty { get; } = new(nameof(Height));

    /// <summary>
    /// Gets the registered property key for <see cref="MinHeight"/>.
    /// </summary>
    static UIProperty MinHeightProperty { get; } = new(nameof(MinHeight));

    /// <summary>
    /// Gets the registered property key for <see cref="MaxHeight"/>.
    /// </summary>
    static UIProperty MaxHeightProperty { get; } = new(nameof(MaxHeight));

    /// <summary>
    /// Gets the registered property key for <see cref="ZIndex"/>.
    /// </summary>
    static UIProperty ZIndexProperty { get; } = new(nameof(ZIndex));

    /// <summary>
    /// Gets the registered property key for <see cref="Margin"/>.
    /// </summary>
    static UIProperty MarginProperty { get; } = new(nameof(Margin));

    /// <summary>
    /// Gets the registered property key for <see cref="Placement"/>.
    /// </summary>
    static UIProperty PlacementProperty { get; } = new(nameof(Placement));

    /// <summary>
    /// Gets the registered property key for <see cref="AlignWithFieldBoxes"/>.
    /// </summary>
    static UIProperty AlignWithFieldBoxesProperty { get; } = new(nameof(AlignWithFieldBoxes));

    /// <summary>
    /// Gets the registered property key for <see cref="Loading"/>.
    /// </summary>
    static UIProperty LoadingProperty { get; } = new(nameof(Loading));

    /// <summary>
    /// Gets the registered property key for <see cref="LoadingStyle"/>.
    /// </summary>
    static UIProperty LoadingStyleProperty { get; } = new(nameof(LoadingStyle));

    /// <summary>
    /// Gets what the component does with the room it was given, optionally overridden per breakpoint (e.g.
    /// collapsed from a given width up).
    /// </summary>
    /// <remarks>
    /// Hidden at every width — by a static value or a controller binding — the server refuses a command or a value the component
    /// or anything inside it sends. That is a guard against a stale or forged page, not the permission itself: an interaction that
    /// hides it (<c>HiddenWhen</c>) lives on the client alone, so who may act belongs in the command or the setter.
    /// </remarks>
    UIResponsive<UIVisibility>? Visibility { get; }

    /// <summary>
    /// Gets whether the component responds to input; false dims it and marks it, and its subtree, inert.
    /// </summary>
    /// <remarks>
    /// False by a static value or a controller binding, the server refuses a command or a value the component or anything inside it
    /// sends. That is a guard against a stale or forged page, not the permission itself: an interaction that disables it
    /// (<c>EnabledWhen</c>) lives on the client alone, so who may act belongs in the command or the setter.
    /// </remarks>
    bool? Enabled { get; }

    /// <summary>
    /// Gets the theme mode forced on this component's subtree, or <see langword="null"/> to inherit
    /// the ambient theme.
    /// </summary>
    UIThemeMode? Theme { get; }

    /// <summary>
    /// Gets where the component sits within its grid cell along the horizontal axis, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UIAlignment>? HorizontalAlignment { get; }

    /// <summary>
    /// Gets where the component sits within its grid cell along the vertical axis, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UIAlignment>? VerticalAlignment { get; }

    /// <summary>
    /// Gets the component width, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UILayoutLength>? Width { get; }

    /// <summary>
    /// Gets the component minimum width, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UILayoutLength>? MinWidth { get; }

    /// <summary>
    /// Gets the component maximum width, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UILayoutLength>? MaxWidth { get; }

    /// <summary>
    /// Gets the component height, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UILayoutLength>? Height { get; }

    /// <summary>
    /// Gets the component minimum height, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UILayoutLength>? MinHeight { get; }

    /// <summary>
    /// Gets the component maximum height, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UILayoutLength>? MaxHeight { get; }

    /// <summary>
    /// Gets the stacking order within the visual tree.
    /// </summary>
    int? ZIndex { get; }

    /// <summary>
    /// Gets the outer spacing around the component, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UIThickness>? Margin { get; }

    /// <summary>
    /// Gets the grid placement, optionally overridden per breakpoint.
    /// </summary>
    UIResponsive<UIGridPlacement>? Placement { get; }

    /// <summary>
    /// Gets whether the component stands level with the boxes of captioned fields beside it — a caption line down, centred on the box —
    /// and on which boxes, per breakpoint. Unset, the compiler decides it wherever the component stands side by side with a thing that
    /// draws a caption row (<see cref="UIFieldBoxes"/>); <see cref="UIFieldBoxAlignment.None"/> keeps it where it is laid out.
    /// </summary>
    /// <remarks>
    /// Render-time only. A panel draws it as its top padding and its least height, anything else as its top margin, set down onto the
    /// band's middle; an authored <c>Padding</c>, <c>MinHeight</c> or <c>Margin</c> replaces them.
    /// </remarks>
    UIResponsive<UIFieldBoxAlignment>? AlignWithFieldBoxes { get; }

    /// <summary>
    /// Gets whether the component is in loading state — a live state a controller turns on and off.
    /// </summary>
    /// <remarks>
    /// While it holds, by a static value or a controller binding, the server refuses a command or a value the component or anything
    /// inside it sends — as the page does.
    /// </remarks>
    bool? Loading { get; }

    /// <summary>
    /// Gets the visual indicator shown while this component or spinner is loading, or <see langword="null"/> to inherit the ambient
    /// or theme loading style.
    /// </summary>
    UILoadingStyle? LoadingStyle { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="SurfaceLoading"/>.
    /// </summary>
    static UIProperty SurfaceLoadingProperty { get; } = new(nameof(SurfaceLoading));

    /// <summary>
    /// Gets whether an overlay surface rooted at this component (a dialog's content root, a side drawer's root, or a <c>FlyoutComponent</c>)
    /// displays the non-blocking top-center three-dot loading wave.
    /// </summary>
    bool? SurfaceLoading { get; }

    /// <summary>
    /// Gets the property bindings declared on the component.
    /// </summary>
    IReadOnlyList<UIBinding> Bindings { get; }

    /// <summary>
    /// Attempts to find a property binding targeting <paramref name="property"/>.
    /// </summary>
    bool TryGetBinding(UIProperty property, out UIBinding binding)
    {
        IReadOnlyList<UIBinding> bindings = Bindings;

        for (var i = 0; i < bindings.Count; i++)
        {
            if (bindings[i].Target.Equals(property))
            {
                binding = bindings[i];
                return true;
            }
        }

        binding = default;
        return false;
    }

    /// <summary>
    /// Gets whether <paramref name="property"/> has an authored property binding on this component.
    /// </summary>
    bool HasBinding(UIProperty property)
        => TryGetBinding(property, out _);

    /// <summary>
    /// Gets whether <paramref name="property"/> has a non-optional authored property binding on this component.
    /// </summary>
    bool HasNonOptionalBinding(UIProperty property)
        => TryGetBinding(property, out UIBinding binding) && !binding.Optional;

    /// <summary>
    /// Gets the client-side interactions declared on the component.
    /// </summary>
    IReadOnlyList<UIInteraction> Interactions { get; }

    /// <summary>
    /// Gets the event handlers declared on the component.
    /// </summary>
    IReadOnlyList<UIEvent> Events { get; }

    /// <summary>
    /// Gets the subtree default rules declared on the component, applied by the compiler to descendants matching each rule's target type.
    /// </summary>
    IReadOnlyList<UIDefaultsRule> Defaults { get; }

    /// <summary>
    /// Registers a command for one of the component's events, with UI action arguments.
    /// </summary>
    IVisualComponent On(string eventName, string command, params KeyValuePair<string, UIActionArgument>[] arguments);

    /// <summary>
    /// Runs a client effect on one of the component's events, with no round trip.
    /// </summary>
    IVisualComponent InteractOn(string eventName, ClientEffect effect);

    /// <summary>
    /// Runs a client effect on one of the component's events raised in the row whose key is <paramref name="rowKey"/> — one menu entry's
    /// press, on the entries' template — in place of the command the event runs for every other row.
    /// </summary>
    IVisualComponent InteractOnRow(string eventName, string rowKey, ClientEffect effect);

    /// <summary>Gets the component shown when this one is right-clicked, normally a <c>MenuComponent</c>.</summary>
    /// <remarks>
    /// Inside an item template, its entries scope <c>ArgCurrentItemKey</c> to themselves, not the row; reach the row with a
    /// <c>Parent</c>-scoped argument.
    /// </remarks>
    IVisualComponent? ContextMenu { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="ShowContextMenu"/>.
    /// </summary>
    static UIProperty ShowContextMenuProperty { get; } = new(nameof(ShowContextMenu));

    /// <summary>
    /// Gets whether a right-click opens the <see cref="ContextMenu"/>; on a host with rows, whether it opens any row's. Off, the menu
    /// stays in the tree and nothing opens it.
    /// </summary>
    bool? ShowContextMenu { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="ActionBar"/>.
    /// </summary>
    static UIProperty ActionBarProperty { get; } = new(nameof(ActionBar));

    /// <summary>
    /// Gets how the component's action bar lines up with it, or <see langword="null"/> for none: the <see cref="ContextMenu"/>'s entries
    /// marked for the bar (a menu item's <c>InActionBar</c>) as icons, and "more" opening the menu itself, floating above the component
    /// once the reader chooses it — a press, a tap, the keyboard's cursor — until a press elsewhere, Escape, or another chosen.
    /// </summary>
    /// <remarks>
    /// A quick view of the menu, not a second list: a press on an icon is that entry's press. Render-time only; a component with an
    /// action bar and no context menu is refused when the view compiles.
    /// </remarks>
    UIActionBarAlignment? ActionBar { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="ActionBarRepeatInMore"/>.
    /// </summary>
    static UIProperty ActionBarRepeatInMoreProperty { get; } = new(nameof(ActionBarRepeatInMore));

    /// <summary>
    /// Gets whether the menu the <see cref="ActionBar"/>'s "more" opens repeats the entries the bar shows (the default), or holds the
    /// rest alone — no caption or rule left with nothing to stand over or between. A right-click and a long press open the whole menu
    /// either way, and a bar whose menu holds nothing more draws no "more".
    /// </summary>
    /// <remarks>Render-time only.</remarks>
    bool? ActionBarRepeatInMore { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="ScrollGroup"/>.
    /// </summary>
    static UIProperty ScrollGroupProperty { get; } = new(nameof(ScrollGroup));

    /// <summary>Gets the scroll group this component belongs to: every component sharing the name scrolls together.</summary>
    /// <remarks>
    /// Driven by whichever one the reader scrolls. Components that mark their shown source lines (e.g. a code field and a Markdown
    /// display) sync line-for-line; otherwise by scroll fraction.
    /// </remarks>
    string? ScrollGroup { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="TextSelectable"/>.
    /// </summary>
    static UIProperty TextSelectableProperty { get; } = new(nameof(TextSelectable));

    /// <summary>
    /// Gets whether the reader can select the words in this component and everything inside it: true lets them (a table whose cells
    /// are copied, a chat bubble), false keeps them out; unset, the place decides — a Text's and a Paragraph's words and a validation
    /// message select, unless they stand in a row, a menu or another control, and nothing else does. The nearest component that says wins.
    /// </summary>
    /// <remarks>
    /// A control's own words (a button's label, a tab, a menu entry, a field's caption), a surface the pointer drags (a row that drags by
    /// itself, a canvas, a grip) and, on a touch screen, anything a long press opens a menu on never select; a field's value always does.
    /// </remarks>
    bool? TextSelectable { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="WindowFoot"/>.
    /// </summary>
    static UIProperty WindowFootProperty { get; } = new(nameof(WindowFoot));

    /// <summary>
    /// Gets whether this component is the window's foot (a chat's composer, a pane's last row): where it stands at the window's bottom
    /// edge the phone's system bar takes its background colour, dimmed by any open modal drawer or dialog veil, and its content sits above the bar.
    /// The page's bottom bar is one by itself.
    /// </summary>
    /// <remarks>Render-time only.</remarks>
    bool? WindowFoot { get; }
}
