using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>
/// Guards that no component stylesheet flattens a responsive layout property into a literal that outranks the <c>var()</c> chain.
/// </summary>
public sealed partial class ResponsivePropertyCollisionTests
{
    /// <summary>
    /// The properties <c>core/runtime.less</c>'s <c>[data-ui-id]</c> rule resolves through the responsive chain, and the longhands of
    /// its two shorthands: a flat <c>margin-top</c> outranks the chain's top as surely as a flat <c>margin</c> does.
    /// </summary>
    private static readonly string[] ResponsiveProperties =
    [
        "width",
        "min-width",
        "max-width",
        "height",
        "min-height",
        "max-height",
        "margin",
        "margin-top",
        "margin-right",
        "margin-bottom",
        "margin-left",
        "margin-block",
        "margin-block-start",
        "margin-block-end",
        "margin-inline",
        "margin-inline-start",
        "margin-inline-end",
        "padding",
        "padding-top",
        "padding-right",
        "padding-bottom",
        "padding-left",
        "padding-block",
        "padding-block-start",
        "padding-block-end",
        "padding-inline",
        "padding-inline-start",
        "padding-inline-end"
    ];

    /// <summary>Flat declarations that are intentional, each carrying the reason the collision can't bite.</summary>
    private static readonly ApprovedFlatDeclaration[] ApprovedFlatDeclarations =
    [
        new("ui-context-menu.less", ".ui-context-menu", "min-width",
            "The popup is a wrapper `WebComponentRendererBase.RenderContextMenu` emits around the menu, not a component root: it carries no `data-ui-id` and no authoring component declares it, so there is no `UIResponsive<T>` property to swallow. The menu *inside* it is a real component and keeps its own chain."),
        new("ui-context-menu.less", ".ui-context-menu", "padding",
            "Same as `min-width` above: renderer-built wrapper, no authoring component, no bound property."),
        new("ui-notification.less", ".ui-notification-host", "padding",
            "Notifications have no authoring component at all — `NotificationEngine` builds these elements in the DOM for `ShowNotificationEffect`, so there is no `UIResponsive<T>` property in existence to swallow and no `data-ui-id` on them. The guard flags them only because it reasonably treats any bare `.ui-*` class as a component root."),
        new("ui-notification.less", ".ui-notification-host", "margin",
            "Same as `padding` above, and it undoes the browser's popover margin: the host is a manual popover the engine opens."),
        new("ui-notification.less", ".ui-notification", "width",
            "Same as `.ui-notification-host` above: engine-built element, no authoring component, no bound property."),
        new("ui-notification.less", ".ui-notification", "padding",
            "Same as `.ui-notification-host` above: engine-built element, no authoring component, no bound property."),
        new("ui-collapsible.less", ".ui-collapsible[data-ui-folding]", "min-width",
            "Only while collapsible-engine.ts slides the fold: the animation drives the size, and the authored minimum would hold the edge where it was. The attribute goes with the slide and the chain returns."),
        new("ui-collapsible.less", ".ui-collapsible[data-ui-folding]", "min-height",
            "The other axis of the same slide."),
        new("ui-collapsible.less", ".ui-collapsible[data-ui-collapsed]:not([data-ui-folding], .ui-menu--rail):is(.ui-side--left, .ui-side--right)", "min-width",
            "Swallowing the authored width is the point: a width was chosen for the panel with its content in it — a menu with its titles on — and holding it collapsed would leave a column of nothing beside the switch. The value comes back the moment the attribute does, because nothing overwrote it — the rule simply outranks the chain while it applies."),
        new("ui-collapsible.less", ".ui-collapsible[data-ui-collapsed]:not([data-ui-folding], .ui-menu--rail):is(.ui-side--left, .ui-side--right)", "width",
            "Same as `min-width` above: collapsed, a vertical panel is as wide as its switch and the authored width is deliberately not in force."),
        new("ui-collapsible.less", ".ui-collapsible[data-ui-collapsed]:not([data-ui-folding], .ui-menu--rail):is(.ui-side--top, .ui-side--bottom)", "min-height",
            "The horizontal half of the same rule: a panel on the top or bottom edge folds its height, not its width."),
        new("ui-collapsible.less", ".ui-collapsible[data-ui-collapsed]:not([data-ui-folding], .ui-menu--rail):is(.ui-side--top, .ui-side--bottom)", "height",
            "Same as `min-height` above."),
        new("ui-tab-overflow.less", ".ui-tabs__strip > .ui-tab-overflow", "margin-inline-start",
            "The strip's \"…\" is a control `strip-overflow.ts` draws inside the strip, not a component root: no `data-ui-id`, no authoring component and no `UIResponsive<T>` margin to swallow; the auto margin holds it at the strip's end."),
        new("ui-card.less", ".ui-card", "padding",
            "Not swallowed but handed on: the card's Padding is read by `.ui-card__content` through the inherited chain, and the root is zero so the header's and footer's rules reach the edge whatever the author set."),
        new("ui-tab-overflow.less", ".ui-tab-overflow", "width",
            "The tab strips' own \"…\" control, rendered by the strip renderers with no authoring component behind it and no `data-ui-id`; nothing binds a size to it."),
        new("ui-tab-overflow.less", ".ui-tab-overflow", "min-width",
            "Same as `width` above: renderer-built control, no authoring component, no bound property."),
        new("ui-tab-overflow.less", ".ui-tab-overflow", "min-height",
            "Same as `width` above."),
        new("ui-tab-overflow.less", ".ui-tab-overflow", "height",
            "Same as `width` above."),
        new("ui-validation.less", ".ui-validation-message--marker", "width",
            "The message line every input renders after its field, drawn as a mark when the field stands in a cell of a grid: a span `RenderValidationMessage` emits, never a component root, with no authoring component and no bound size. The guard flags it only because it treats any bare `.ui-*` class as a root."),
        new("ui-validation.less", ".ui-validation-message--marker", "height",
            "Same as `width` above."),
        new("ui-validation.less", ".ui-validation-message--marker", "padding",
            "Same as `width` above."),
        new("ui-validation.less", ".ui-validation-mark", "width",
            "The copy of that mark `ValidationEngine` puts in the cell the field shares — a span it builds in the DOM, with no authoring component and no `data-ui-id` behind it. Same shape as `.ui-validation-message--marker` above."),
        new("ui-validation.less", ".ui-validation-mark", "height",
            "Same as `width` above."),
        new("ui-icon.less", ".ui-icon.ui-icon-stand-in", "width",
            "The glyph a picture shows while it has none: a span `IconValueRenderer.RenderStandInGlyph` and `icon-stand-in.ts` put inside the icon or the picture's box, never a component root, with no `data-ui-id` and no bound size; `auto` lets its inset fill the ground in place of `.ui-icon`'s 1em."),
        new("ui-icon.less", ".ui-icon.ui-icon-stand-in", "height",
            "Same as `width` above."),
        new("ui-tab-overflow.less", ".ui-tab-overflow", "padding",
            "Same as `width` above."),
        new("ui-input.less", "input.ui-field", "height",
            "The text field an input renders inside its box, never the component root: no `data-ui-id`, and an authored Height sizes the root, not this line. One line tall because an empty field's placeholder takes the browser's own line height, which no stylesheet overrides."),
        new("ui-badge.less", ".ui-badge", "padding",
            "BadgeComponent is not an IContainerComponent and exposes no Padding property, so nothing can be swallowed."),
        new("ui-badge.less", ".ui-badge[data-ui-badge-icon]:not([data-ui-badge-title], .ui-badge-variant--plain)", "padding",
            "Same as `.ui-badge` above — no Padding property exists on Badge; this only squares up the icon-only variant."),
        new("ui-badge.less", ".ui-badge.ui-badge-variant--plain", "padding",
            "Same as `.ui-badge` above — no Padding property exists on Badge; a plain badge has no pill to pad."),
        new("ui-badge.less", ".ui-badge.ui-badge-variant--plain", "min-height",
            "For a text's badge, which has no chain; on a component root `.ui-badge-variant--plain[data-ui-id]` right below puts the chain back with the plain badge's own floor, 0, so an authored MinHeight still wins."),
        new("ui-icon.less", ".ui-icon", "width",
            "Deliberate: `.ui-icon` is also worn by nested `.xxx__icon` glyphs, which must NOT inherit the host's --ui-width. The `.ui-icon[data-ui-id]` rule below it restores the chain for a real IconComponent root."),
        new("ui-icon.less", ".ui-icon", "height",
            "Paired with the `width` entry above — same nested-glyph reasoning."),
        new("ui-file-tile.less", ".ui-file-tile", "padding",
            "Deliberate, same shape as `.ui-icon`: an image input shelf's square for a file wears the tile's face inside the input, where the input's own --ui-padding would reach it; `.ui-file-tile[data-ui-id]` restores the chain for a FileTileComponent root."),
        new("ui-badge.less", ".ui-badge", "max-width",
            "Deliberate, same shape as `.ui-icon`: nested `.xxx__badge` elements must not inherit the host's --ui-max-width; `.ui-badge[data-ui-id]` restores the chain for a BadgeComponent root."),
        new("ui-badge.less", ".ui-badge", "min-height",
            "Paired with the `max-width` entry above — same nested-badge reasoning."),
        new("ui-key-value-action.less", ".ui-key-value-action", "padding",
            "KeyValueActionComponent derives from ItemsComponentBase, not ContainerComponentBase/BorderedRegionComponentBase, so it exposes no Padding property."),
        new("ui-key-value-action.less", ".ui-key-value-action--no-border", "padding",
            "Same as `.ui-key-value-action` above — no Padding property exists; this only drops the inset when the border is off."),
        new("ui-scroll.less", ".ui-scroll.ui-scroll-x--auto > [data-ui-id]", "width",
            "Deliberate: horizontal scrolling only works if the single child is allowed to exceed the container, so this must beat the child's own Width."),
        new("ui-scroll.less", ".ui-scroll.ui-scroll-x--auto > [data-ui-id]", "min-width",
            "Paired with the `width` entry above — keeps the child filling the viewport while content is narrower than the container."),
        new("ui-scroll.less", ".ui-scroll.ui-scroll-x--always > [data-ui-id]", "width",
            "Same rule as the `ui-scroll-x--auto` entry above; the two selectors share one declaration block."),
        new("ui-scroll.less", ".ui-scroll.ui-scroll-x--always > [data-ui-id]", "min-width",
            "Same rule as the `ui-scroll-x--auto` entry above; the two selectors share one declaration block."),
        new("ui-input.less", ".ui-field", "min-width",
            "`.ui-field` is the input element inside a field, never a component root: the authoring properties belong to the input around it, which keeps its own chain. The guard flags it only because it reasonably treats any bare `.ui-*` class as a root."),
        new("ui-input.less", ".ui-field", "margin",
            "Same as `min-width` above — the reset that strips the browser's own chrome off the inner input element."),
        new("ui-input.less", ".ui-field", "padding",
            "Same as `min-width` above — the box around the field draws the padding, the input element must not."),
        new("ui-validation.less", ".ui-validation-message", "padding",
            "The error line is a part of an input, not a component of its own: no `data-ui-id`, no authoring component, nothing to swallow."),
        new("ui-tooltip.less", ".ui-tooltip", "max-width",
            "There is one tooltip element for the whole page and `TooltipEngine` builds it in the DOM — no authoring component, no `data-ui-id`, nothing to swallow. Same shape as `.ui-notification` above."),
        new("ui-tooltip.less", ".ui-tooltip", "padding",
            "Same as `max-width` above: engine-built element, no authoring component, no bound property."),
        new("ui-tooltip.less", ".ui-tooltip--card", "max-width",
            "Card layout modifier on the same engine-built singleton `.ui-tooltip` element — no authoring component and no `data-ui-id`."),
        new("ui-tooltip.less", ".ui-tooltip--card", "padding",
            "Same as `.ui-tooltip--card` `max-width` above: engine-built singleton element."),
        new("ui-tooltip.less", ".ui-tooltip--card-top", "max-width",
            "Top-stacked card layout modifier on the same engine-built singleton `.ui-tooltip` element — no authoring component and no `data-ui-id`."),
        new("ui-tooltip.less", ".ui-tooltip--card-top", "padding",
            "Same as `.ui-tooltip--card-top` `max-width` above: engine-built singleton element."),
        new("ui-tooltip.less", ".ui-tooltip:is([data-ui-tooltip-severity], [data-ui-tooltip-accent])", "padding-left",
            "The same page-wide tooltip as `.ui-tooltip` above, carrying a validation severity or semantic accent bar: engine-built, nothing to swallow."),
        new("ui-action-bar.less", ".ui-action-bar:not(.ui-action-bar--strip)", "padding",
            "The action bar is built in the DOM by `ActionBarEngine` inside the host the reader chose — no authoring component, no `data-ui-id`, nothing to swallow. Same shape as `.ui-tooltip` above."),
        new("ui-action-bar.less", ".ui-action-bar:not(.ui-action-bar--strip)", "max-width",
            "Same as `padding` above: engine-built element, no authoring component, no bound property."),
        new("ui-action-bar.less", ".ui-action-bar--strip", "margin-bottom",
            "The row of a bar's icons atop a context menu a long press opened, built by `ContextMenuEngine` in the menu: engine-built, no authoring component, no `data-ui-id`."),
        new("ui-action-bar.less", ".ui-action-bar--strip", "padding-bottom",
            "Same as `margin-bottom` above."),
        new("ui-badge.less", ".ui-badge[data-ui-badge-icon][data-ui-badge-title]:not(.ui-badge-variant--plain)", "padding-inline-start",
            "Same as `.ui-badge` — no Padding property exists on Badge; a glyph's own air stands in for the word's start padding."),
        new("ui-badge.less", ".ui-badge:not([data-ui-badge-icon], [data-ui-badge-title], .ui-badge-variant--plain)", "width",
            "For a nested text's or option's dot badge, which has no chain; `.ui-badge[data-ui-id]` right below puts the chain back with the 8 px dot size so an authored Width still wins."),
        new("ui-badge.less", ".ui-badge:not([data-ui-badge-icon], [data-ui-badge-title], .ui-badge-variant--plain)", "min-height",
            "Paired with the `width` entry above — `.ui-badge[data-ui-id]` restores the `--ui-min-height` chain on a component root."),
        new("ui-badge.less", ".ui-badge:not([data-ui-badge-icon], [data-ui-badge-title], .ui-badge-variant--plain)", "height",
            "Paired with the `width` entry above — `.ui-badge[data-ui-id]` restores the `--ui-height` chain on a component root."),
        new("ui-badge.less", ".ui-badge:not([data-ui-badge-icon], [data-ui-badge-title], .ui-badge-variant--plain)", "padding-inline",
            "Same as `.ui-badge` — no Padding property exists on Badge; an empty badge is a dot."),
        new("ui-badge.less", ".ui-badge[data-ui-badge-title=\"compact\"]:not([data-ui-badge-icon], .ui-badge-variant--plain)", "min-width",
            "For a text's or option's badge, which has no chain; `.ui-badge[data-ui-id]` right below puts the chain back with the compact badge's square floor, so an authored MinWidth still wins."),
        new("ui-badge.less", ".ui-badge[data-ui-badge-title=\"compact\"]:not([data-ui-badge-icon], .ui-badge-variant--plain)", "padding-inline",
            "Same as `.ui-badge` — no Padding property exists on Badge; a compact count keeps a 0.375em inset clear of the 4 px corner radius."),
        new("ui-input.less", "), .ui-input--underline > .ui-field-box", "padding-left",
            "`.ui-field-box` is the box an input draws around its field, a part inside the component root and never a root itself; the guard flags it only because its class has no BEM element name. Its selector list opens with a `:is()` the reader cuts at its comma."),
        new("ui-input.less", "), .ui-input--underline > .ui-field-box", "padding-right",
            "Same as `padding-left` above."),
        new("ui-input.less", ".ui-input--ghost > .ui-field-box", "padding-left",
            "Same as the Underline box above: a part inside the input, never a root."),
        new("ui-input.less", ".ui-input--ghost > .ui-field-box", "padding-right",
            "Same as `padding-left` above."),
        new("ui-notification.less", ".ui-notification", "padding-left",
            "Same as `.ui-notification` `padding` above: engine-built element, no authoring component, no bound property."),
        new("ui-progress.less", ".ui-progress--circular", "width",
            "Nothing is swallowed — the chain is moved. On a ring the authored size is the ring's, and it is re-declared through the same `--ui-width` chain on `.ui-progress__dial`, which is the ring; the root goes back to `auto` so a label can stand beside it. The custom properties inherit, so the author's value still arrives."),
        new("ui-progress.less", ".ui-progress--circular", "height",
            "Paired with the `width` entry above — same relocation of the chain onto the ring."),
        new("ui-sheet.less", "[data-ui-sheet][popover] .ui-menu-item:not(.ui-action-bar > *, .ui-temporal-input__time-cell)", "min-height",
            "Swallowing a desktop entry's authored MinHeight is the point: once a popup menu is presented as a phone bottom sheet (`[data-ui-sheet][popover]`), every entry takes a 48 px (`3rem`) touch row alongside role-based options and menu items."),
        new("ui-temporal-input.less", ".ui-calendar[data-ui-id]", "max-width",
            "Swallowing the authored MaxWidth is the point: a calendar in place is never wider than the grid a date input's popup draws, whatever room or Width it is given, so a larger MaxWidth has nothing to allow and a smaller one would only leave the grid, held at its floor, overflowing the root. An authored Width below the grid still applies.")
    ];

    [Fact]
    public void ComponentStylesShouldNotFlattenResponsiveProperties()
    {
        HashSet<string> rootClassNames = ReadRendererClassNames("*ComponentRenderer.cs");
        HashSet<string> partClassNames = ReadRendererClassNames("*RegionRenderer.cs");

        Assert.NotEmpty(rootClassNames);
        Assert.NotEmpty(partClassNames);

        var stylesheets = Directory.GetFiles(GetComponentStylesDirectory(), "*.less");

        Assert.NotEmpty(stylesheets);

        HashSet<string> approved = [.. ApprovedFlatDeclarations.Select(entry => entry.Key)];
        List<string> violations = [];

        foreach (var stylesheet in stylesheets)
        {
            foreach (LessDeclaration declaration in LessStyleSheet.ReadDeclarations(stylesheet))
            {
                if (!ResponsiveProperties.Contains(declaration.Property, StringComparer.Ordinal))
                    continue;

                if (!StylesComponentRoot(declaration.Selector, partClassNames))
                    continue;

                var selector = NormalizeSelector(declaration.Selector);

                if (approved.Contains(ApprovedFlatDeclaration.BuildKey(declaration.FileName, selector, declaration.Property)))
                    continue;

                violations.Add($"{declaration.FileName}:{declaration.Line}  {selector} {{ {declaration.Property} }}");
            }
        }

        Assert.True(violations.Count == 0,
            $"{violations.Count} flat responsive-property declaration(s) sit on an element that carries `data-ui-id`, so they " +
            $"override core/runtime.less's responsive var() chain and silently swallow the matching authoring property. " +
            $"Replace each with `.ui-responsive-property(<property>, --ui-<property>, <the current literal>)`, or add it to " +
            $"ApprovedFlatDeclarations with a reason if the collision is genuinely harmless:" +
            $"{Environment.NewLine}{string.Join(Environment.NewLine, violations.Order(StringComparer.Ordinal))}");
    }

    /// <summary>Collects the <c>ClassName</c> a family of renderers stamps on the element it owns.</summary>
    private static HashSet<string> ReadRendererClassNames(string fileNamePattern)
    {
        IEnumerable<string> names = Directory
            .GetFiles(GetRenderersDirectory(), fileNamePattern, SearchOption.AllDirectories)
            .SelectMany(path => ClassNameRegex().Matches(File.ReadAllText(path)))
            .Select(match => match.Groups[1].Value);

        return [.. names];
    }

    private static string GetRenderersDirectory()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web.Renderers");

    private static string GetComponentStylesDirectory()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "components");

    /// <summary>
    /// Whether a rule's subject can carry <c>data-ui-id</c> — inverted (assume root, exclude provable inner
    /// parts) because shared modifier classes land on roots without carrying the root's own name.
    /// </summary>
    private static bool StylesComponentRoot(string selector, HashSet<string> partClassNames)
    {
        // `:has()`/`:not()`/`:where()` arguments describe another element, not the subject's own classes.
        var compound = StripFunctionalArguments(LessStyleSheet.GetSubjectCompound(selector));

        // A pseudo-element is a generated box, never the component root itself.
        if (compound.Contains("::", StringComparison.Ordinal))
            return false;

        if (compound.Contains("[data-ui-id]", StringComparison.Ordinal))
            return true;

        List<string> classNames = ExtractClassNames(compound);

        // A bare element or pseudo-class subject (`from`, `img`, `:root`) is not a component.
        if (classNames.Count == 0)
            return false;

        foreach (var className in classNames)
        {
            // A BEM element name or a region renderer's own class pins the subject to an inner element.
            if (className.Contains("__", StringComparison.Ordinal) || IsPartClassName(className, partClassNames))
                return false;
        }

        return true;
    }

    private static string StripFunctionalArguments(string compound)
    {
        StringBuilder result = new(compound.Length);
        var depth = 0;

        foreach (var character in compound)
        {
            switch (character)
            {
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
                default:
                    if (depth == 0)
                        _ = result.Append(character);

                    break;
            }
        }

        return result.ToString();
    }

    private static List<string> ExtractClassNames(string compound)
    {
        List<string> classNames = [];

        foreach (Match match in ClassSelectorRegex().Matches(compound))
            classNames.Add(match.Groups[1].Value);

        return classNames;
    }

    private static bool IsPartClassName(string className, HashSet<string> partClassNames)
    {
        if (partClassNames.Contains(className))
            return true;

        foreach (var partClassName in partClassNames)
        {
            if (className.StartsWith(partClassName, StringComparison.Ordinal)
                && className.AsSpan(partClassName.Length).StartsWith("--", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string NormalizeSelector(string selector)
        => string.Join(' ', selector.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// The add-ons' stylesheets, linked after the core's, win a tie with <c>[data-ui-id]</c>'s chain by order: a flat value on a
    /// package's component root swallows its <c>MinWidth</c> or a <c>MaxWidth</c> set for one tier. Only the roots their renderers
    /// stamp are judged, since a package's inner parts are not all BEM-named.
    /// </summary>
    [Fact]
    public void PackageStylesShouldNotFlattenResponsiveProperties()
    {
        var addOns = Path.Combine(RepositoryPaths.Root(), "addons");

        if (!Directory.Exists(addOns))
            return;
        HashSet<string> rootClassNames = [.. Directory.GetFiles(addOns, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(path => AddOnRootClassRegex().Matches(File.ReadAllText(path)))
            .Select(match => match.Groups[1].Value)];
        List<string> stylesheets = [.. Directory.GetDirectories(addOns)
            .SelectMany(addOn => Directory.GetDirectories(Path.Combine(addOn, "src")))
            .Select(project => Path.Combine(project, "Client", "src", "styles"))
            .Where(Directory.Exists)
            .SelectMany(styles => Directory.GetFiles(styles, "*.less"))];

        Assert.Contains("ui-chart", rootClassNames);
        Assert.Contains("ui-graph", rootClassNames);
        Assert.NotEmpty(stylesheets);

        List<string> violations = [];

        foreach (var stylesheet in stylesheets)
        {
            foreach (LessDeclaration declaration in LessStyleSheet.ReadDeclarations(stylesheet))
            {
                if (!ResponsiveProperties.Contains(declaration.Property, StringComparer.Ordinal))
                    continue;

                List<string> classNames = ExtractClassNames(StripFunctionalArguments(LessStyleSheet.GetSubjectCompound(declaration.Selector)));

                if (classNames.Any(rootClassNames.Contains) && !classNames.Any(className => className.Contains("__", StringComparison.Ordinal)))
                    violations.Add($"{declaration.FileName}:{declaration.Line}  {NormalizeSelector(declaration.Selector)} {{ {declaration.Property} }}");
            }
        }

        Assert.True(violations.Count == 0,
            $"{violations.Count} flat responsive-property declaration(s) sit on an add-on's component root; replace each with " +
            $"`.ui-responsive-property(<property>, --ui-<property>, <the current literal>)`:" +
            $"{Environment.NewLine}{string.Join(Environment.NewLine, violations.Order(StringComparer.Ordinal))}");
    }

    [GeneratedRegex(@"ClassName\s*=>\s*""([^""]+)""")]
    private static partial Regex ClassNameRegex();

    [GeneratedRegex(@"\.([A-Za-z][A-Za-z0-9_-]*)")]
    private static partial Regex ClassSelectorRegex();

    /// <summary>An add-on renderer's root class: its <c>ClassName</c>, or the constant a shared base or a table's root stamps.</summary>
    [GeneratedRegex(@"(?:ClassName\s*=>|(?:Root|Grid)ClassName\s*=)\s*""(ui-[a-z-]+)""")]
    private static partial Regex AddOnRootClassRegex();

    private readonly record struct ApprovedFlatDeclaration(string FileName, string Selector, string Property, string Reason)
    {
        public string Key => BuildKey(FileName, Selector, Property);

        public static string BuildKey(string fileName, string selector, string property)
            => $"{fileName}|{selector}|{property}";
    }
}
