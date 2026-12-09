// A table that scrolls sideways shades each edge it can still scroll toward, read back from the compiled stylesheet: two layers stuck
// to the box's edges, over the header and the rows, faded by the box's own scroll timeline — none where the browser has no timeline,
// none on a table that fits, the start left to a pinned table's last pinned column, and no `:has()`.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

const scrolling = ".ui-table:is(.ui-scroll-x--auto, .ui-scroll-x--always)";

/** The `@supports (animation-timeline: scroll())` block's own text. */
function timelineBlock(): string {
    const marker = "@supports (animation-timeline: scroll()) {";
    let found = "";

    for (let at = css.indexOf(marker); at >= 0; at = css.indexOf(marker, at + 1)) {
        let depth = 0;
        let end = at + marker.length - 1;

        do {
            if (css[end] === "{")
                depth++;
            else if (css[end] === "}")
                depth--;

            end++;
        } while (depth > 0);

        found += css.slice(at, end);
    }

    return found;
}

/** The declarations of the rule in `text` whose selector list is exactly `selector`: one that starts a rule, not a list's last part. */
function declarations(text: string, selector: string): string {
    for (let start = text.indexOf(`${selector} {`); start >= 0; start = text.indexOf(`${selector} {`, start + 1)) {
        const before = text.slice(0, start).trimEnd().at(-1);

        if (before === "{" || before === "}")
            return text.slice(text.indexOf("{", start) + 1, text.indexOf("}", start));
    }

    assert.fail(`No rule for ${selector}.`);
}

test("only where scroll-driven animations run: the box names its sideways timeline, and the layers follow it", () => {
    const block = timelineBlock();

    assert.match(declarations(block, `${scrolling} > .ui-table__scroll`), /scroll-timeline: --ui-table-x x;/);

    const layers = declarations(block, `${scrolling}:not(.ui-table--pinned) > .ui-table__scroll::before,\n  ${scrolling} > .ui-table__scroll::after`);

    assert.match(layers, /position: sticky;/);
    assert.match(layers, /pointer-events: none;/);
    // Unseen at rest: a box that fits has no timeline, and an animation on none draws nothing.
    assert.match(layers, /opacity: 0;/);
    assert.match(layers, /animation-timeline: --ui-table-x;/);
    // Over every track and the band, header and host rows already there: no track is added to the box's grid.
    assert.match(layers, /grid-row: 1 \/ span 3;/);
    assert.match(layers, /grid-column: 1 \/ -1;/);
    // Above the sticky header (2) and level with a pinned caption, later in the tree.
    assert.match(layers, /z-index: 3;/);
    assert.doesNotMatch(layers, /animation:/, "the shorthand would reset the timeline");
});

test("the start shades in over the first stretch of the scroll and the end out over the last, each on its own edge", () => {
    const block = timelineBlock();
    const start = declarations(block, `${scrolling}:not(.ui-table--pinned) > .ui-table__scroll::before`);
    const end = declarations(block, `${scrolling} > .ui-table__scroll::after`);

    // Into the ground the table stands on, not a light strip on a dark page.
    assert.match(start, /left: 0;[\s\S]*linear-gradient\(to right, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-start;[\s\S]*animation-range: 0px 1rem;/);
    assert.match(end, /right: 0;[\s\S]*linear-gradient\(to left, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-end;[\s\S]*animation-range: calc\(100% - 1rem\) 100%;/);
    assert.match(css, /@keyframes ui-scroll-edge-start \{\s*from \{\s*opacity: 0;\s*\}\s*to \{\s*opacity: 1;/);
    assert.match(css, /@keyframes ui-scroll-edge-end \{\s*from \{\s*opacity: 1;\s*\}\s*to \{\s*opacity: 0;/);
});

test("the edge's shade is the one a pinned column casts over what scrolled under it", () => {
    assert.match(css, /\.ui-table\[data-ui-table-scrolled\][^{]*::after \{\s*box-shadow: 2px 0 6px var\(--ui-ground, var\(--ui-color-background\)\);/);
});

test("less motion leaves the shades on the scroll's own length, as a strip's fade", () => {
    assert.match(css, /\.ui-button-group,\s*\[data-ui-scroll-fade\],\s*\.ui-table > \.ui-table__scroll::before,\s*\.ui-table > \.ui-table__scroll::after,\s*:is\([^)]+\)::before,\s*:is\([^)]+\)::after \{\s*animation-duration: auto !important;/);
});

test("a button group wears mask-image: none at rest so fitting strips keep ClearType subpixel AA, activating its fade mask only while scroll(self inline) runs", () => {
    assert.match(css, /@supports \(animation-timeline: scroll\(\)\) \{\s*\.ui-button-group \{\s*mask-image: none;[\s\S]*?animation-name: ui-strip-fade-mask, ui-strip-fade-start, ui-strip-fade-end;[\s\S]*?animation-composition: replace, add, add;[\s\S]*?animation-timeline: scroll\(self inline\);/);
    assert.match(css, /@keyframes ui-strip-fade-mask \{\s*from,\s*to \{\s*mask-image:/);
});

test("dropdown lists and popup menus declare a vertical scroll timeline and sticky top/bottom edge shades", () => {
    const block = timelineBlock();

    for (const scroller of [
        ".ui-select__popup",
        ".ui-search > .ui-select__popup > .ui-select__list",
        ".ui-context-menu",
        ".ui-split-button__menu",
        ".ui-menu__submenu[data-ui-menu-flyout]",
        ".ui-language-switcher__menu",
        ".ui-theme-switcher__menu",
        ".ui-tab-overflow__menu",
        ".ui-pager__sizes"
    ])
        assert.match(declarations(block, scroller), /scroll-timeline: --ui-popup-y y;/, scroller);

    const selectPadBefore = declarations(block, ".ui-select__popup:where(:not([data-ui-sheet], .ui-search > *)):not(:empty)");
    const selectPadAfter = declarations(block, ".ui-select__popup:where(:not([data-ui-sheet], .ui-search > *, [data-ui-triggers][data-ui-search-waiting]:not([data-ui-input-prefix-icon]) > *)):not(:empty)");
    const selectBefore = declarations(block, ".ui-select__popup:where(:not([data-ui-sheet], .ui-search > *)):not(:empty)::before");
    const selectAfter = declarations(block, ".ui-select__popup:where(:not([data-ui-sheet], .ui-search > *, [data-ui-triggers][data-ui-search-waiting]:not([data-ui-input-prefix-icon]) > *)):not(:empty)::after");

    assert.match(selectPadBefore, /padding-top: 0;/);
    assert.match(selectPadAfter, /padding-bottom: 0;/);
    assert.match(selectBefore, /top: 0;/);
    assert.match(selectBefore, /animation-name: ui-scroll-edge-start;/);
    assert.match(selectBefore, /animation-range: 0px 1rem;/);
    assert.match(selectBefore, /linear-gradient\(to bottom, color-mix\(in srgb, var\(--ui-color-shadow\) 64%, transparent\), transparent\)/);
    assert.match(selectAfter, /bottom: 0;/);
    assert.match(selectAfter, /animation-name: ui-scroll-edge-end;/);
    assert.match(selectAfter, /animation-range: calc\(100% - 1rem\) 100%;/);
    assert.match(selectAfter, /linear-gradient\(to top, color-mix\(in srgb, var\(--ui-color-shadow\) 64%, transparent\), transparent\)/);
});

test("a vertical scroller with ScrollFade masks its top and bottom edges along its own block scroll timeline", () => {
    const block = timelineBlock();
    const faded = declarations(block, "[data-ui-scroll-fade]:is(.ui-scroll-y--auto, .ui-scroll-y--always)");

    assert.match(faded, /mask-image: linear-gradient\(to bottom, transparent, #000 var\(--ui-scroll-fade-start\), #000 calc\(100% - var\(--ui-scroll-fade-end\)\), transparent\);/);
    assert.match(faded, /animation-name: ui-scroll-fade-start, ui-scroll-fade-end;/);
    assert.match(faded, /animation-timeline: scroll\(self block\);/);
    assert.match(faded, /animation-range: 0px 1rem, calc\(100% - 1rem\) 100%;/);
});

test("a dialog preset's stack fits the dialog's max-height and lets its scroll container take the remaining height", () => {
    const minHeightZero = "min-height: var\\(--ui-min-height-xxl, var\\(--ui-min-height-xl, var\\(--ui-min-height-md, var\\(--ui-min-height-sm, var\\(--ui-min-height, 0\\)\\)\\)\\)\\);";
    assert.match(css, new RegExp(`\\.ui-dialog__surface > \\.ui-container \\{\\s*${minHeightZero}\\s*overflow-clip-margin: 8px;\\s*\\}`));
    assert.match(css, new RegExp(`\\.ui-dialog__surface > \\.ui-stack-panel \\{\\s*${minHeightZero}\\s*overflow-clip-margin: 8px;\\s*\\}`));
    assert.match(css, new RegExp(`\\.ui-dialog__surface > \\.ui-stack-panel > \\.ui-scroll \\{\\s*flex: 0 1 auto;\\s*${minHeightZero}[\\s\\S]*?\\}`));
});

test("an expander's header action is positioned out of the header's height flow and centres on any header height", () => {
    assert.match(css, /\.ui-expander\[open\]::details-content \{[\s\S]*?content-visibility 0s allow-discrete;/);
    assert.match(css, /\.ui-expander__header-action \{\s*position: absolute;\s*top: calc\(0\.75rem \+ \(var\(--ui-expander-header-line-height, var\(--ui-text-title-line-height, 1\.75rem\)\) - 1\.5rem\) \/ 2\);/);
    assert.match(css, /\.ui-expander--quiet > \.ui-expander__header-action \{\s*top: calc\(\(var\(--ui-expander-header-line-height, var\(--ui-text-caption-line-height, 1rem\)\) - 1\.5rem\) \/ 2\);\s*right: 0;\s*\}/);
    assert.match(css, /@supports \(anchor-name: --ui-expander-header\) and \(align-self: anchor-center\) \{[\s\S]*?\.ui-expander--has-action > \.ui-expander__header-action \{\s*position-anchor: --ui-expander-header;\s*inset-block: -1rem;\s*align-self: anchor-center;\s*\}\s*\}/);
});
