// A glyph edge (StackPanel.GlyphEdge, and by default the core's own bands: a card header's far end, an input's header action, a tab
// strip's actions, a toast's close) hangs the first or last quiet button it shows past the edge by what stands between its box and what
// it shows — fitted before first paint and kept live across breakpoints and DOM mutations by `glyph-edge.ts`, styled via flat attribute
// hooks in the compiled stylesheet.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, installFakeDom } from "./fake-dom.ts";

const width = 900;

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, clearTimeout, innerWidth: 900, innerHeight: 844 },
    matchMedia: (query: string) => ({ get matches() { return width >= Number(/min-width: (\d+)px/.exec(query)?.[1] ?? 0); }, addEventListener: () => undefined })
});

const { fitAllGlyphEdges, fitGlyphEdges } = await import("../src/rendering/glyph-edge.ts");

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** The declarations of the rule whose selector ends with `ending`. */
function inset(ending: string): string {
    const match = new RegExp(`\\)${literal(ending)} \\{([^}]*)\\}`).exec(css);

    assert.ok(match, `no rule ending ${ending}`);

    return match[1];
}

function literal(text: string): string {
    return text.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}

test("flat hang attributes hang the edge's quiet control once for every kind and size, with no nth-child(of) bands in CSS", () => {
    assert.doesNotMatch(css, /ui-stack-panel--glyph-(?:start|end) > :nth-(?:last-)?child\(1 of |ui-tabs__actions\) > :nth-last-child\(1 of /, "combinatorial :nth-child(of) glyph-edge bands are gone");
    assert.match(css, /\[data-ui-glyph-hang\]\[data-ui-glyph-hang\]:is\(\[data-ui-glyph-hang="start"\], \[data-ui-glyph-hang="both"\]\) \{\s*margin-inline-start: calc\(-1 \* var\(--ui-glyph-inset\) \* var\(--ui-glyph-hang-start, 1\)\);/);
    assert.match(css, /\[data-ui-glyph-hang\]\[data-ui-glyph-hang\]:is\(\[data-ui-glyph-hang="end"\], \[data-ui-glyph-hang="both"\]\) \{\s*margin-inline-end: calc\(-1 \* var\(--ui-glyph-inset\) \* var\(--ui-glyph-hang-end, 1\)\);/);

    assert.match(css, /--ui-glyph-box: 2rem;\s*--ui-glyph-size: 1\.125rem;\s*--ui-glyph-inset: calc\(\(var\(--ui-glyph-box\) - var\(--ui-glyph-size\)\) \/ 2\);/, "a medium button's 32 px box round its 18 px glyph: 7 px");
    assert.match(css, /\.ui-button--small \{\s*--ui-glyph-box: 1\.5rem;\s*--ui-glyph-size: 1rem;/, "a small one's 24 px round 16 px: 4 px");
});

test("an icon-only button with an IconSize of its own hangs by that glyph, which its root carries", () => {
    assert.match(inset("[data-ui-icon-size=\"small\"]"), /--ui-glyph-size: 0\.875rem;/);
    assert.match(inset("[data-ui-icon-size=\"medium\"]"), /--ui-glyph-size: 1\.25rem;/);
    assert.match(inset("[data-ui-icon-size=\"large\"]"), /--ui-glyph-size: 1\.5rem;/);
    assert.ok(css.indexOf("[data-ui-icon-size=\"small\"] {") > css.indexOf(").ui-theme-switcher {"));
});

test("a button with words (title or description) is not hung on a glyph edge while quiet icon buttons, switchers, quiet selects and quiet flyouts are", () => {
    const worded = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "", "data-ui-text-title": "" });
    const described = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "", "data-ui-text-description": "" });
    const iconOnly = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "" });
    const row = FakeElement.of("ui-stack-panel ui-stack-panel--glyph-start ui-stack-panel--glyph-end").append(worded, described, iconOnly);

    fitGlyphEdges(row as unknown as Element, "md");
    assert.equal(worded.getAttribute("data-ui-glyph-hang"), null);
    assert.equal(described.getAttribute("data-ui-glyph-hang"), null);
    assert.equal(iconOnly.getAttribute("data-ui-glyph-hang"), "end");

    const lone = FakeElement.of("ui-button ui-button--link", { "data-ui-text-icon": "" });
    const bothRow = FakeElement.of("ui-stack-panel ui-stack-panel--glyph-start ui-stack-panel--glyph-end").append(lone);

    fitGlyphEdges(bothRow as unknown as Element, "md");
    assert.equal(lone.getAttribute("data-ui-glyph-hang"), "both");
});

test("the switchers and quiet selects hang too: the theme switcher by its glyph, the language switcher and quiet select by their trigger padding", () => {
    assert.match(css, /\(\.ui-button--ghost, \.ui-button--link\)/);
    assert.match(css, /:is\(\.ui-button\[data-ui-text-icon\]:not\(\[data-ui-text-title\], \[data-ui-text-description\]\), \.ui-theme-switcher, \.ui-language-switcher\)/);
    assert.match(css, /\.ui-select\.ui-select--quiet:is\(\.ui-select\.ui-input--title-inside, \.ui-select:not\(\[data-ui-text-title\], \[data-ui-text-icon\], \[data-ui-text-badge-icon\], \[data-ui-text-badge-title\]\)\)/);
    assert.match(inset(".ui-theme-switcher"), /--ui-glyph-size: 1\.125rem;/);
    assert.match(inset(".ui-language-switcher"), /--ui-glyph-inset: 0\.75rem;/);
    assert.match(inset(".ui-select--quiet"), /--ui-glyph-inset: 0\.5rem;/);
    assert.match(inset(".ui-select--quiet.ui-input--small"), /--ui-glyph-inset: 0\.375rem;/);
    assert.match(inset(".ui-select--quiet.ui-input--large"), /--ui-glyph-inset: 0\.75rem;/);

    const quietSelect = FakeElement.of("ui-select ui-select--quiet");
    const flyoutAnchorButton = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "" });
    const flyout = FakeElement.of("ui-flyout", { "data-ui-glyph-hung": "" }).append(
        FakeElement.of("ui-flyout__anchor").append(flyoutAnchorButton)
    );
    const panel = FakeElement.of("ui-stack-panel ui-stack-panel--glyph-start ui-stack-panel--glyph-end").append(quietSelect, flyout);

    fitGlyphEdges(panel as unknown as Element, "md");
    assert.equal(quietSelect.getAttribute("data-ui-glyph-hang"), "start");
    assert.equal(flyoutAnchorButton.getAttribute("data-ui-glyph-hang"), "end");
});

test("the core's own bands are edges by default: a card header's far end (with content), an input's header action, and a tab strip's actions", () => {
    const cardButton = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "" });
    const cardHeader = FakeElement.of("ui-card__header ui-card__header--content").append(
        FakeElement.of("ui-card__header-action").append(cardButton)
    );
    const bareCardButton = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "" });
    const bareCardHeader = FakeElement.of("ui-card__header ui-card__header--action").append(
        FakeElement.of("ui-card__header-action").append(bareCardButton)
    );
    const inputButton = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "" });
    const inputAction = FakeElement.of("ui-input__header-action").append(inputButton);
    const tabButton = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "" });
    const tabsActions = FakeElement.of("ui-tabs__actions").append(tabButton);
    const root = FakeElement.of("ui-root").append(cardHeader, bareCardHeader, inputAction, tabsActions);

    fitAllGlyphEdges(root as unknown as ParentNode, "md");
    assert.equal(cardButton.getAttribute("data-ui-glyph-hang"), "end");
    assert.equal(bareCardButton.getAttribute("data-ui-glyph-hang"), null);
    assert.equal(inputButton.getAttribute("data-ui-glyph-hang"), "end");
    assert.equal(tabButton.getAttribute("data-ui-glyph-hang"), "end");
});

test("an input's header action keeps its compact 16 px box round its 14 px glyph flush with the field's end and 2 px clear of its top rule", () => {
    assert.match(css, /\.ui-input__header-action > \.ui-button--ghost:is\(\.ui-button\[data-ui-text-icon\]:not\(\[data-ui-text-title\], \[data-ui-text-description\]\), \.ui-theme-switcher, \.ui-language-switcher\),[\s\S]*?\.ui-input__header-action > \.ui-stack-panel\.ui-orientation--horizontal > \.ui-flyout > \.ui-flyout__anchor > \.ui-select\.ui-select--quiet[^{]*\{\s*--ui-glyph-box: 1rem;\s*--ui-glyph-size: 0\.875rem;\s*--ui-glyph-inset: 0px;/);
});

test("a tab strip's action hangs by a field action's small box round its glyph, whatever the button's size", () => {
    assert.match(css, /\.ui-tabs__actions > \.ui-button--ghost:is\(\.ui-button\[data-ui-text-icon\]:not\(\[data-ui-text-title\], \[data-ui-text-description\]\), \.ui-theme-switcher, \.ui-language-switcher\),[\s\S]*?\.ui-tabs__actions > \.ui-tabs__tab-actions > \.ui-flyout > \.ui-flyout__anchor > \.ui-select\.ui-select--quiet[^{]*\{\s*--ui-glyph-box: 1\.5rem;/);
});

test("a toast's close hangs past the toast's end by its 4 px inset, its cross on the content's edge", () => {
    const close = /\n\.ui-notification__close \{([^}]*)\}/.exec(css)?.[1] ?? "";

    assert.match(close, /--ui-glyph-inset: calc\(\(1\.5rem - 1rem\) \/ 2\);/);
    assert.match(close, /margin-inline-end: calc\(-1 \* var\(--ui-glyph-inset\) \* var\(--ui-glyph-hang-end, 1\)\);/);
});

test("hidden children, collapsed tier controls, single-language switchers and forwarded rows resolve the real edge control", () => {
    const activeAction = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "" });
    const hiddenTabAction = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "" });
    const singleLang = FakeElement.of("ui-language-switcher ui-language-switcher--single ui-button--ghost");
    const collapsedMd = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "", "data-ui-visibility-md": "collapsed" });
    const tabsActions = FakeElement.of("ui-tabs__actions").append(
        FakeElement.of("ui-tabs__tab-actions").append(activeAction),
        FakeElement.of("ui-tabs__tab-actions", { hidden: "" }).append(hiddenTabAction),
        singleLang,
        collapsedMd
    );

    fitGlyphEdges(tabsActions as unknown as Element, "md");
    assert.equal(activeAction.getAttribute("data-ui-glyph-hang"), "end");
    assert.equal(hiddenTabAction.getAttribute("data-ui-glyph-hang"), null);
    assert.equal(collapsedMd.getAttribute("data-ui-glyph-hang"), null);

    fitGlyphEdges(tabsActions as unknown as Element, "xl");
    assert.equal(activeAction.getAttribute("data-ui-glyph-hang"), null);
    assert.equal(collapsedMd.getAttribute("data-ui-glyph-hang"), "end");
});

test("a pinned side's own drawer button is not shown where a pin holds, and no pin is shown below the extra-large breakpoint", () => {
    const pin = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "", "data-ui-drawer-pin": "left-side" });
    const toggle = FakeElement.of("ui-button ui-button--ghost", { "data-ui-text-icon": "", "data-ui-drawer-toggle": "left-side" });
    const headerRow = FakeElement.of("ui-stack-panel ui-stack-panel--glyph-end").append(pin, toggle);
    const shell = FakeElement.of("", {
        "data-ui-root": "",
        "data-ui-side-drawers": "always",
        "data-ui-pinned-left-side": ""
    }).append(headerRow);

    fitGlyphEdges(headerRow as unknown as Element, "md");
    assert.equal(pin.getAttribute("data-ui-glyph-hang"), null, "below xl a pin is hidden and the drawer toggle stands on the edge");
    assert.equal(toggle.getAttribute("data-ui-glyph-hang"), "end");

    fitGlyphEdges(headerRow as unknown as Element, "xl");
    assert.equal(toggle.getAttribute("data-ui-glyph-hang"), null, "from xl up a pinned side hides its drawer toggle so the pin stands on the edge");
    assert.equal(pin.getAttribute("data-ui-glyph-hang"), "end");
    assert.ok(shell);
});

test("a glyph-edge panel, a horizontal row on its edge, and any unframed clipping grid or stack around it leave a hung button's 24 px and the 8 px frame reach uncut", () => {
    assert.match(css, /\[data-ui-id\]\[data-ui-clip-reach="glyph"\]:not\(\[data-ui-has-border\], \[data-ui-has-surface-color\], \[data-ui-surface-image\]\),\s*\.ui-stack-panel:is\(\.ui-stack-panel--glyph-start, \.ui-stack-panel--glyph-end\)\[data-ui-id\],\s*:is\(\.ui-stack-panel--glyph-start, :is\(\.ui-stack-panel--glyph-end, \.ui-card__header--content > \.ui-card__header-action, \.ui-input__header-action, \.ui-tabs__actions\)\) > \.ui-stack-panel\.ui-orientation--horizontal\[data-ui-id\]:not\(\[data-ui-has-border\], \[data-ui-has-surface-color\], \[data-ui-surface-image\]\) \{\s*overflow-clip-margin: 32px;/);
});

test("0 px and 2 px glyph-edge rows compensate the seam between framed controls and quiet controls while widening non-quiet pairs to 8 px", () => {
    assert.match(css, /\.ui-stack-panel--wrap\[data-ui-glyph-row\] \{\s*row-gap: 0\.25rem;\s*\}/);
    assert.match(css, /\[data-ui-glyph-seam="pair-0"\] \{\s*margin-inline-start: 0\.5rem;\s*\}/);
    assert.match(css, /\[data-ui-glyph-seam="pair-2"\] \{\s*margin-inline-start: calc\(0\.5rem - 2px\);\s*\}/);
    assert.match(css, /\[data-ui-glyph-seam="inset"\] \{\s*margin-inline-start: var\(--ui-glyph-inset\);\s*\}/);
    assert.match(css, /\[data-ui-glyph-seam="quiet-md"\] \{\s*margin-inline-start: calc\(\(2rem - 1\.125rem\) \/ 2\);\s*\}/);
    assert.match(css, /\[data-ui-glyph-seam="quiet-sm"\] \{\s*margin-inline-start: calc\(\(1\.5rem - 1rem\) \/ 2\);\s*\}/);

    const framedA = FakeElement.of("ui-button ui-button--outline", { "data-ui-text-title": "" });
    const framedB = FakeElement.of("ui-button ui-button--primary", { "data-ui-text-title": "" });
    const quietSmall = FakeElement.of("ui-button ui-button--ghost ui-button--small", { "data-ui-text-icon": "" });
    const framedC = FakeElement.of("ui-button ui-button--outline", { "data-ui-text-title": "" });
    const margined = FakeElement.of("ui-button ui-button--outline", { "data-ui-text-title": "", style: "--ui-margin: 12px" });
    const row2 = FakeElement.of("ui-stack-panel ui-orientation--horizontal ui-stack-panel--glyph-end", {
        style: "--ui-stack-panel-spacing: 2px"
    }).append(framedA, framedB, quietSmall, framedC, margined);

    fitGlyphEdges(row2 as unknown as Element, "md");
    assert.equal(row2.getAttribute("data-ui-glyph-row"), "2");
    assert.equal(framedB.getAttribute("data-ui-glyph-seam"), "pair-2");
    assert.equal(quietSmall.getAttribute("data-ui-glyph-seam"), "inset");
    assert.equal(framedC.getAttribute("data-ui-glyph-seam"), "quiet-sm");
    assert.equal(margined.getAttribute("data-ui-glyph-seam"), null);
});
