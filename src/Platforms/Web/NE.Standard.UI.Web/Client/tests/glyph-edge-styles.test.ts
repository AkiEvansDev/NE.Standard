// A glyph edge (StackPanel.GlyphEdge, and by default the core's own bands: a card header's far end, a tab strip's actions, a toast's
// close) hangs the first or last quiet button it shows past the edge by what stands between its box and what it shows — an icon's
// glyph, a label's words, a switcher's glyph — read back from the compiled
// stylesheet: a drawer's own button the shell hides for its side's state is not the one shown, a row on the edge passes it on to its
// own child, and each kind and size reads its inset from one rule.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** The edge's rules, one per band: a selector reading the edge's last shown child and the declarations it hangs by. */
const endRules = [...css.matchAll(/([^{}]*ui-tabs__actions\) > :nth-last-child\(1 of [^{}]*)\{([^}]*)\}/g)].map(match => ({ selector: match[1], body: match[2] }));

/** The declarations of the rule whose selector ends with `ending`. */
function inset(ending: string): string {
    const match = new RegExp(`\\)${literal(ending)} \\{([^}]*)\\}`).exec(css);

    assert.ok(match, `no rule ending ${ending}`);

    return match[1];
}

function literal(text: string): string {
    return text.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}

test("each band hangs the edge's button once for every kind and size, by the inset its kind and size set", () => {
    assert.equal(endRules.length, 5, "one rule per width band, not one per band and size");

    for (const rule of endRules)
        assert.match(rule.body, /margin-inline-end: calc\(-1 \* var\(--ui-glyph-inset\) \* var\(--ui-glyph-hang-end, 1\)\);/);

    assert.match(css, /--ui-glyph-box: 2rem;\s*--ui-glyph-size: 1\.125rem;\s*--ui-glyph-inset: calc\(\(var\(--ui-glyph-box\) - var\(--ui-glyph-size\)\) \/ 2\);/, "a medium button's 32 px box round its 18 px glyph: 7 px");
    assert.match(css, /\.ui-button--small \{\s*--ui-glyph-box: 1\.5rem;\s*--ui-glyph-size: 1rem;/, "a small one's 24 px round 16 px: 4 px");
});

test("an icon-only button with an IconSize of its own hangs by that glyph, which its root carries", () => {
    assert.match(inset("[data-ui-icon-size=\"small\"]"), /--ui-glyph-size: 0\.875rem;/);
    assert.match(inset("[data-ui-icon-size=\"medium\"]"), /--ui-glyph-size: 1\.25rem;/);
    assert.match(inset("[data-ui-icon-size=\"large\"]"), /--ui-glyph-size: 1\.5rem;/);
    // After the sizes and the switcher's own glyph, so an authored IconSize wins over both.
    assert.ok(css.indexOf("[data-ui-icon-size=\"small\"] {") > css.indexOf(").ui-theme-switcher {"));
});

test("a button with words is not hung on a glyph edge", () => {
    for (const rule of endRules)
        assert.match(rule.selector, /\.ui-button\[data-ui-text-icon\]:not\(\[data-ui-text-title\]\)/);
});

test("the switchers and quiet selects hang too: the theme switcher by its glyph, the language switcher and quiet select by their trigger padding", () => {
    assert.match(css, /\(\.ui-button--ghost, \.ui-button--link\)/);
    assert.match(css, /:is\(\.ui-button\[data-ui-text-icon\]:not\(\[data-ui-text-title\]\), \.ui-theme-switcher, \.ui-language-switcher\)/);
    assert.match(css, /\.ui-select\.ui-select--quiet:is\(\.ui-input--title-inside, :not\(\[data-ui-text-title\], \[data-ui-text-icon\], \[data-ui-text-badge-icon\], \[data-ui-text-badge-title\]\)\)/);
    assert.match(inset(".ui-theme-switcher"), /--ui-glyph-size: 1\.125rem;/);
    assert.match(inset(".ui-language-switcher"), /--ui-glyph-inset: 0\.75rem;/);
    assert.match(inset(".ui-select--quiet"), /--ui-glyph-inset: 0\.5rem;/);
    assert.match(inset(".ui-select--quiet.ui-input--small"), /--ui-glyph-inset: 0\.375rem;/);
    assert.match(inset(".ui-select--quiet.ui-input--large"), /--ui-glyph-inset: 0\.75rem;/);
});

test("the core's own bands are edges by default: a card header's far end, an input's header action, and a tab strip's actions", () => {
    for (const rule of endRules)
        assert.match(rule.selector, /:is\(\.ui-stack-panel--glyph-end, \.ui-card__header--content > \.ui-card__header-action, \.ui-input__header-action, \.ui-tabs__actions\)/);
});

test("an input's header action keeps its compact 16 px box round its 14 px glyph flush with the field's end and 2 px clear of its top rule", () => {
    assert.match(css, /\.ui-input__header-action > :is\(:is\(\.ui-button\[data-ui-text-icon\]:not\(\[data-ui-text-title\]\), \.ui-theme-switcher, \.ui-language-switcher\):is\(\.ui-button--ghost, \.ui-button--link\), \.ui-select\.ui-select--quiet[^{]*\),\n\.ui-input__header-action > \.ui-stack-panel\.ui-orientation--horizontal > [^{]*\{\s*--ui-glyph-box: 1rem;\s*--ui-glyph-size: 0\.875rem;\s*--ui-glyph-inset: 0px;/);
});

test("a tab strip's action hangs by a field action's small box round its glyph, whatever the button's size", () => {
    assert.match(css, /\.ui-tabs__actions > :is\(:is\(\.ui-button\[data-ui-text-icon\]:not\(\[data-ui-text-title\]\), \.ui-theme-switcher, \.ui-language-switcher\):is\(\.ui-button--ghost, \.ui-button--link\), \.ui-select\.ui-select--quiet[^{]*\),\n\.ui-tabs__actions > \.ui-tabs__tab-actions > [^{]*\{\s*--ui-glyph-box: 1\.5rem;/);
});

test("a toast's close hangs past the toast's end by its 4 px inset, its cross on the content's edge", () => {
    const close = /\n\.ui-notification__close \{([^}]*)\}/.exec(css)?.[1] ?? "";

    assert.match(close, /--ui-glyph-inset: calc\(\(1\.5rem - 1rem\) \/ 2\);/);
    assert.match(close, /margin-inline-end: calc\(-1 \* var\(--ui-glyph-inset\) \* var\(--ui-glyph-hang-end, 1\)\);/);
});

test("a hidden child, as a tab's actions behind another tab, is not the one shown", () => {
    for (const rule of endRules)
        assert.match(rule.selector, /:not\(\.ui-hidden, \[hidden\], /);
});

test("a pinned side's own drawer button is not shown where a pin holds, and no pin is below the extra-large breakpoint", () => {
    const narrow = endRules.find(rule => rule.selector.includes("data-ui-visibility='collapsed'"));
    const medium = endRules.find(rule => rule.selector.includes("data-ui-visibility-md='collapsed'"));
    const extraLarge = endRules.find(rule => rule.selector.includes("data-ui-visibility-xl='collapsed'"));

    assert.ok(narrow !== undefined && medium !== undefined && extraLarge !== undefined);
    assert.match(extraLarge.selector, /\[data-ui-pinned-left-side\] \[data-ui-drawer-toggle='left-side'\]/);
    assert.match(extraLarge.selector, /\[data-ui-pinned-right-side\] \[data-ui-drawer-toggle='right-side'\]/);
    assert.doesNotMatch(narrow.selector, /data-ui-pinned/, "below the extra-large breakpoint a pinned side is a drawer still");
    assert.doesNotMatch(medium.selector, /data-ui-pinned/, "below the extra-large breakpoint a pinned side is a drawer still");
    assert.match(narrow.selector, /\[data-ui-drawer-pin\][,)]/, "a pin means nothing there");
    assert.match(medium.selector, /\[data-ui-drawer-pin\][,)]/, "a pin means nothing there");
});

test("a language switcher with one language, which draws nothing, is not the one shown", () => {
    for (const rule of endRules)
        assert.match(rule.selector, /\.ui-language-switcher--single/);
});

test("a row on the edge passes it on to its own last child, as the tab in front's actions do", () => {
    for (const rule of endRules)
        assert.match(rule.selector, /\)\):is\(\.ui-orientation--horizontal, \.ui-tabs__tab-actions\) > :nth-last-child\(1 of /);
});

test("a glyph-edge panel, a horizontal row on its edge, and any unframed clipping grid or stack around it leave a hung button's 24 px and the 8 px frame reach uncut", () => {
    assert.match(css, /\[data-ui-id\]\[data-ui-clip-reach="glyph"\]:not\(\[style\*="--ui-border-thickness"\], \[style\*="--ui-surface-color"\], \[style\*="--ui-bg-image"\]\),\s*\.ui-stack-panel:is\(\.ui-stack-panel--glyph-start, \.ui-stack-panel--glyph-end\)\[data-ui-id\],\s*:is\(\.ui-stack-panel--glyph-start, :is\(\.ui-stack-panel--glyph-end, \.ui-card__header--content > \.ui-card__header-action, \.ui-input__header-action, \.ui-tabs__actions\)\) > \.ui-stack-panel\.ui-orientation--horizontal\[data-ui-id\]:not\(\[style\*="--ui-border-thickness"\], \[style\*="--ui-surface-color"\], \[style\*="--ui-bg-image"\]\) \{\s*overflow-clip-margin: 32px;/);
});

test("0 px and 2 px glyph-edge rows compensate the seam between framed controls and quiet controls while widening non-quiet pairs to 8 px", () => {
    assert.match(css, /\[style\*='--ui-stack-panel-spacing: 0px'\][^{}+]*\) > :not\([^{}+]*\):not\(\.ui-hidden, \[hidden\], \[data-ui-visibility='collapsed'\], \.ui-language-switcher--single, \[style\*='--ui-margin'\], \.ui-tabs__tab-actions\) \+ :not\([^{}+]*\):not\(\.ui-hidden, \[hidden\], \[data-ui-visibility='collapsed'\], \.ui-language-switcher--single, \[style\*='--ui-margin'\], \.ui-tabs__tab-actions\) \{\s*margin-inline-start: 0\.5rem;\s*\}/);
    assert.match(css, /\[style\*='--ui-stack-panel-spacing: 2px'\][^{}+]*\.ui-tabs__actions > \.ui-tabs__tab-actions\)\) > :not\([^{}+]*\):not\(\.ui-hidden, \[hidden\], \[data-ui-visibility='collapsed'\], \.ui-language-switcher--single, \[style\*='--ui-margin'\], \.ui-tabs__tab-actions\) \+ :not\([^{}+]*\):not\(\.ui-hidden, \[hidden\], \[data-ui-visibility='collapsed'\], \.ui-language-switcher--single, \[style\*='--ui-margin'\], \.ui-tabs__tab-actions\) \{\s*margin-inline-start: calc\(0\.5rem - 2px\);\s*\}/);
    assert.match(css, /:not\(\.ui-button--ghost, \.ui-button--link, \.ui-flyout\[data-ui-glyph-hung\], \.ui-select--quiet, \.ui-input--ghost\):not\([^{}+]*\) \+ :is\([^{}+]*\),\s*:is\([^{}+]*\) > :not\([^{}+]*\) \+ \.ui-flyout\[data-ui-glyph-hung\]:not\([^{}+]*\) > \.ui-flyout__anchor > :is\([^{}]*\) \{\s*margin-inline-start: var\(--ui-glyph-inset\);\s*\}/);
    assert.match(css, /row-gap: 0\.25rem;/, "wrapped glyph-edge rows keep 4 px vertical gap");
    assert.match(css, /margin-inline-start: calc\(\(2rem - 1\.125rem\) \/ 2\);/, "medium quiet control before framed control adds 7 px");
    assert.match(css, /margin-inline-start: calc\(\(1\.5rem - 1rem\) \/ 2\);/, "small quiet icon button or flyout before framed control adds 4 px");
});
