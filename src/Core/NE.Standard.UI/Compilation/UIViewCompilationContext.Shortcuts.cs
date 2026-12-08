using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.BuiltIns;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;

namespace NE.Standard.UI.Compilation;

/// <summary>
/// Key chords: the view's own, compiled as events and effect interactions of its content, and every literal chord a control or a menu
/// entry carries, checked against the page's one registry (<c>shortcut-engine.ts</c>), which fires a chord claimed twice nowhere.
/// </summary>
internal sealed partial class UIViewCompilationContext
{
    private readonly List<UIShortcut> _shortcuts = [];
    private IVisualComponent? _content;

    public void AddShortcuts(IReadOnlyList<UIShortcut> shortcuts)
    {
        ArgumentNullException.ThrowIfNull(shortcuts);

        _shortcuts.AddRange(shortcuts);
    }

    /// <summary>
    /// Refuses a chord that names no key, one the browser keeps for itself, one in a template every row repeats, and one claimed twice
    /// where the page reads a chord page-wide with a control or the view's own among the claims; a context menu's entry acts on the
    /// row under the keyboard and a split button's popup menu acts only while open, so neither claims page-wide.
    /// </summary>
    private void ValidateShortcuts()
    {
        Dictionary<string, List<ShortcutClaim>> claimsByChord = [with(StringComparer.Ordinal)];

        for (var i = 0; i < _componentOrder.Count; i++)
        {
            IVisualComponent component = _componentOrder[i];
            ShortcutScope scope = ShortcutScopeOf(component.Id);

            if (component is IButtonComponent { Shortcut: string chord })
            {
                if (scope.Kind == ShortcutScopeKind.Template)
                    throw new InvalidOperationException($"'{component.Id}' has the shortcut '{chord}' in a template, which every row repeats, so every row would claim it and none would fire; put it on the row's context menu, whose entry acts on the row under the keyboard.");

                ClaimShortcut(claimsByChord, chord, new ShortcutClaim($"'{component.Id}'", Entry: false, scope));
            }

            if (component is IBindableItemsComponent items)
            {
                // The menu's own place: a context menu's entries act on the row under the keyboard, and are no page-wide claim; an
                // owner's own menu keeps the chords its owner answers in its own focus, in every row's copy as outside one.
                ShortcutScope entries = scope.Kind == ShortcutScopeKind.Template && IsShortcutOwnersMenu(component.Id) ? ShortcutScope.Page : scope;

                for (var j = 0; j < items.Items.Count; j++)
                {
                    if (items.Items[j] is IMenuItemModel entry)
                        ClaimMenuShortcuts(claimsByChord, component.Id, entry, entries);
                }
            }
        }

        for (var i = 0; i < _shortcuts.Count; i++)
            ClaimShortcut(claimsByChord, _shortcuts[i].Chord, new ShortcutClaim("the view's own shortcut", Entry: false, ShortcutScope.Page));
    }

    /// <summary>
    /// Where a component's chord is read: inside a context menu or split button popup menu, scoped to that popup; inside a template
    /// (a row, a group header), by every copy; inside a dialog, flyout panel or tab page, scoped to that surface; else page-wide.
    /// </summary>
    private ShortcutScope ShortcutScopeOf(string componentId)
    {
        for (var id = componentId; id is not null; id = _parentByComponentId[id])
        {
            if (TryGetDialogKey(id, out var dialogKey))
                return ShortcutScope.Overlay($"dialog:{dialogKey}");

            if (!_slotByRootComponentId.TryGetValue(id, out UIComponentSlot? slot))
                continue;

            if (slot.Kind == UIComponentSlotKind.ContextMenu || IsSplitButtonMenu(slot))
                return ShortcutScope.PopupMenu;

            if (slot.Kind is UIComponentSlotKind.Template or UIComponentSlotKind.TemplateVariant or UIComponentSlotKind.GroupTemplate)
                return ShortcutScope.Template;

            if (IsFlyoutContent(slot, out var flyoutId))
                return ShortcutScope.Overlay($"flyout:{flyoutId}");

            if (IsTabBranch(slot, out var tabScope))
                return ShortcutScope.Tab(tabScope);
        }

        return ShortcutScope.Page;
    }

    private bool TryGetDialogKey(string authoringComponentId, out string key)
    {
        UIComponentId id = GetComponentId(authoringComponentId);

        for (var i = 0; i < _dialogs.Count; i++)
        {
            if (_dialogs[i].RootComponentId == id)
            {
                key = _dialogs[i].Key;
                return true;
            }
        }

        key = string.Empty;
        return false;
    }

    private bool IsSplitButtonMenu(UIComponentSlot slot)
        => slot.Kind == UIComponentSlotKind.Region && slot.Key == RegionNames.Menu
            && _components[GetAuthoringId(slot.OwnerComponentId)] is ISplitButtonComponent;

    private bool IsFlyoutContent(UIComponentSlot slot, out string flyoutId)
    {
        if (slot.Kind == UIComponentSlotKind.Region && slot.Key == RegionNames.Content)
        {
            var ownerId = GetAuthoringId(slot.OwnerComponentId);
            if (_components[ownerId].TypeKey == FlyoutComponent.ComponentTypeKey)
            {
                flyoutId = ownerId;
                return true;
            }
        }

        flyoutId = string.Empty;
        return false;
    }

    private bool IsTabBranch(UIComponentSlot slot, out string tabScope)
    {
        if (slot.Kind == UIComponentSlotKind.Region && TabRegionNames.TryGetTabKey(slot.Key, out var tabKey))
        {
            var ownerId = GetAuthoringId(slot.OwnerComponentId);
            if (_components[ownerId].TypeKey == TabsComponent.ComponentTypeKey)
            {
                tabScope = $"{ownerId}:{tabKey}";
                return true;
            }
        }

        tabScope = string.Empty;
        return false;
    }

    /// <summary>Whether a menu is a region of a control that answers its menus' chords itself (<see cref="IShortcutOwnerComponent"/>).</summary>
    private bool IsShortcutOwnersMenu(string menuId)
        => _slotByRootComponentId.TryGetValue(menuId, out UIComponentSlot? slot) && slot.Kind == UIComponentSlotKind.Region
            && _components[GetAuthoringId(slot.OwnerComponentId)] is IShortcutOwnerComponent;

    private static void ClaimShortcut(Dictionary<string, List<ShortcutClaim>> claimsByChord, string chord, ShortcutClaim claim)
    {
        var owner = claim.Owner;

        // Blank is no chord at all: the renderer writes none.
        if (string.IsNullOrWhiteSpace(chord))
            return;

        if (!UIKeyChord.TryParse(chord, out UIKeyChord parsed))
            throw new InvalidOperationException($"{owner} has the shortcut '{chord}', which names no key; write it as Ctrl+Shift+P, a letter, a digit, a sign such as / or a key's name such as Delete or F2.");

        // Refused, not warned of: the browser never raises these on a page, so the chord would fire nothing, ever.
        if (parsed.IsReservedByBrowser)
            throw new InvalidOperationException($"{owner} has the shortcut '{chord}', which the browser keeps for itself (a new, closed or restored tab or window, the next or previous tab, quitting; Ctrl is ⌘ on macOS) and never hands to a page.");

        if (claim.Scope.Kind == ShortcutScopeKind.PopupMenu)
            return;

        if (!claimsByChord.TryGetValue(parsed.Key, out List<ShortcutClaim>? existingClaims))
        {
            claimsByChord.Add(parsed.Key, [claim]);
            return;
        }

        for (var i = 0; i < existingClaims.Count; i++)
        {
            ShortcutClaim existing = existingClaims[i];

            if (!ScopesCollide(existing.Scope, claim.Scope))
                continue;

            // Two menu entries pass: a menu comes with what owns it, twice for two of them (two graphs' Save), and an entry's chord labels
            // a key its owner answers in its own focus. With a control or the view's own among them, the chord is the page's, and lost.
            if (existing.Entry && claim.Entry)
                continue;

            throw new InvalidOperationException($"The shortcut '{chord}' is claimed by both {existing.Owner} and {owner}; the page fires a chord claimed twice for neither.");
        }

        existingClaims.Add(claim);
    }

    private static bool ScopesCollide(ShortcutScope first, ShortcutScope second)
        => (first.Kind, second.Kind) switch
        {
            (ShortcutScopeKind.Overlay, ShortcutScopeKind.Overlay) => string.Equals(first.Key, second.Key, StringComparison.Ordinal),
            (ShortcutScopeKind.Overlay, _) or (_, ShortcutScopeKind.Overlay) => false,
            (ShortcutScopeKind.Tab, ShortcutScopeKind.Tab) => string.Equals(first.Key, second.Key, StringComparison.Ordinal),
            (ShortcutScopeKind.Page, ShortcutScopeKind.Page) or (ShortcutScopeKind.Page, ShortcutScopeKind.Tab) or (ShortcutScopeKind.Tab, ShortcutScopeKind.Page) => true,
            _ => false
        };

    private static void ClaimMenuShortcuts(Dictionary<string, List<ShortcutClaim>> claimsByChord, string menuId, IMenuItemModel entry, ShortcutScope scope)
    {
        if (entry.Shortcut is string chord)
        {
            if (scope.Kind == ShortcutScopeKind.Template)
                throw new InvalidOperationException($"'{menuId}' entry '{entry.Id}' has the shortcut '{chord}' in a template, which every row repeats, so every row would claim it and none would fire; put it on the row's context menu, whose entry acts on the row under the keyboard.");

            ClaimShortcut(claimsByChord, chord, new ShortcutClaim($"'{menuId}' entry '{entry.Id}'", Entry: true, scope));
        }

        foreach (IMenuItemModel child in entry.Items)
            ClaimMenuShortcuts(claimsByChord, menuId, child, scope);
    }

    /// <summary>The view's chords that run a command, as events of its content.</summary>
    private void AddShortcutEvents(List<CompiledUIEvent> events, Dictionary<BindingTemplateKey, CompiledUIBindingTemplate> templatesByKey, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        foreach (UIShortcut shortcut in _shortcuts)
        {
            if (shortcut.Action is not UIAction action)
                continue;

            IVisualComponent content = RequireContent();
            UIEvent shortcutEvent = new(ShortcutEventName(shortcut), action);

            EnsureCommandFits(content, shortcutEvent);

            events.Add(new CompiledUIEvent
            {
                Id = CreateEventId(),
                Address = new CompiledUIEventAddress(GetComponentId(content.Id), shortcutEvent.Name),
                Command = action.Command,
                Arguments = BuildActionArguments(content, action, templatesByKey, componentContexts, rootPath)
            });
        }
    }

    private IVisualComponent RequireContent()
        => _content ?? throw new InvalidOperationException("A view with shortcuts of its own needs a content region to raise them on.");

    /// <summary>The event a view's chord is raised as on its content: the chord as authored, its parts trimmed.</summary>
    private static string ShortcutEventName(UIShortcut shortcut)
        => EventNames.ShortcutPrefix + string.Join('+', shortcut.Chord.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The view's chords that run an effect, as interactions on its content's event, with no round trip.</summary>
    private void AddShortcutInteractions(List<CompiledUIInteraction> interactions)
    {
        foreach (UIShortcut shortcut in _shortcuts)
        {
            if (shortcut.Effect is null)
                continue;

            IVisualComponent content = RequireContent();

            interactions.Add(BuildInteraction(content, new UIInteraction(content.Id, ShortcutEventName(shortcut), shortcut.Effect)));
        }
    }

    /// <summary>Who claims a chord in its scope, as the refusal names it, and whether it is a menu's entry.</summary>
    private readonly record struct ShortcutClaim(string Owner, bool Entry, ShortcutScope Scope);

    private readonly record struct ShortcutScope(ShortcutScopeKind Kind, string Key)
    {
        public static ShortcutScope Page => new(ShortcutScopeKind.Page, string.Empty);

        public static ShortcutScope PopupMenu => new(ShortcutScopeKind.PopupMenu, string.Empty);

        public static ShortcutScope Template => new(ShortcutScopeKind.Template, string.Empty);

        public static ShortcutScope Overlay(string key) => new(ShortcutScopeKind.Overlay, key);

        public static ShortcutScope Tab(string key) => new(ShortcutScopeKind.Tab, key);
    }

    private enum ShortcutScopeKind
    {
        Page,
        PopupMenu,
        Template,
        Overlay,
        Tab
    }
}
