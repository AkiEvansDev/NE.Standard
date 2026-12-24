// Unified scroll-edge ground fades and border-preserving scroller masks, read back from the compiled stylesheet:
// 1rem sticky/overlay ground-fade overlays on tables (both sideways and non-sideways via `.ui-table__fade-y` + `timeline-scope`),
// items views (`.ui-items-view__fade-y` + `--ui-items-y`), trees (`.ui-tree__fade-y` + `--ui-tree-y`), popup lists/menus,
// panel popups (`Flyout`, `ColorInput`, `TemporalInput`), and mobile sheets — guarded by `forced-colors: none`,
// shifting table start fades past `--ui-table-pin-edge` without `box-shadow` halos or `:has()`, while `.ui-scroll[data-ui-scroll-fade]`
// containers use a 4-layer border-preserving `padding-box` mask.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

const scrolling = ".ui-table:is(.ui-scroll-x--auto, .ui-scroll-x--always)";
const nonSideways = ".ui-table:not(.ui-scroll-x--auto, .ui-scroll-x--always)";

/** The `@supports (animation-timeline: scroll())` blocks' own text. */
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

/** All declarations across rules in `text` whose selector list is exactly `selector`. */
function declarations(text: string, selector: string): string {
    const escaped = selector.replaceAll(/[.*+?^${}()|[\]\\]/g, "\\$&").replaceAll(/\s+/g, "\\s+");
    const pattern = new RegExp(`(?<=[{}])\\s*${escaped}\\s*\\{([^}]*)\\}`, "g");
    const matches = Array.from(text.matchAll(pattern), match => match[1]);

    assert.ok(matches.length > 0, `No rule for ${selector}.`);

    return matches.join("\n");
}

test("only where scroll-driven animations run under forced-colors: none: sideways tables fade 1rem inline edges and shift past pinned columns", () => {
    const block = timelineBlock();

    assert.match(declarations(block, `${scrolling} > .ui-table__scroll`), /scroll-timeline: --ui-table-x x, --ui-table-y y;/);

    const layers = declarations(block, `${scrolling} > .ui-table__scroll::before,\n${scrolling} > .ui-table__scroll::after`);

    assert.match(layers, /position: sticky;/);
    assert.match(layers, /pointer-events: none;/);
    assert.match(layers, /opacity: 0;/);
    assert.match(layers, /animation-timeline: --ui-table-x;/);
    assert.match(layers, /grid-row: 1 \/ span 3;/);
    assert.match(layers, /grid-column: 1 \/ -1;/);
    assert.match(layers, /width: 1rem;/);
    assert.match(layers, /z-index: 3;/);
    assert.doesNotMatch(layers, /animation:/, "the shorthand would reset the timeline");

    const start = declarations(block, `${scrolling} > .ui-table__scroll::before`);
    const pinnedStart = declarations(block, `.ui-table.ui-table--pinned:is(.ui-scroll-x--auto, .ui-scroll-x--always) > .ui-table__scroll::before`);
    const end = declarations(block, `${scrolling} > .ui-table__scroll::after`);

    assert.match(start, /left: 0;[\s\S]*linear-gradient\(to right, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-start;[\s\S]*animation-range: 0px 1rem;/);
    assert.match(pinnedStart, /--ui-table-pin-edge: inherit;\s*left: calc\(var\(--ui-table-grip-lead, 0px\) \+ var\(--ui-table-pin-edge, 0px\)\);/);
    assert.match(end, /right: 0;[\s\S]*linear-gradient\(to left, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-end;[\s\S]*animation-range: calc\(100% - 1rem\) 100%;/);
    assert.doesNotMatch(css, /data-ui-table-scrolled/, "pinned column box-shadow halos are replaced by --ui-table-pin-edge start ground fade");
    assert.doesNotMatch(css, /:has\(/);
});

test("table ScrollFade uses the flex-column .ui-table__fade-y overlay across both sideways and non-sideways timeline-scope tables", () => {
    const block = timelineBlock();
    const fadeHost = ".ui-table > .ui-table__scroll > .ui-table__host[data-ui-scroll-fade]:is(.ui-scroll-y--auto, .ui-scroll-y--always):not(:empty) + .ui-table__fade-y";

    assert.match(declarations(css, ".ui-table__fade-y"), /display: none;/);
    assert.match(declarations(block, `${nonSideways} > .ui-table__scroll`), /timeline-scope: --ui-table-y;/);
    assert.match(declarations(block, `${nonSideways} > .ui-table__scroll > .ui-table__host[data-ui-scroll-fade]:is(.ui-scroll-y--auto, .ui-scroll-y--always)`), /scroll-timeline: --ui-table-y y;/);

    const overlay = declarations(block, fadeHost);
    const before = declarations(block, `${fadeHost}::before`);
    const after = declarations(block, `${fadeHost}::after`);

    assert.match(overlay, /grid-row: 3;[\s\S]*grid-column: 1 \/ -1;[\s\S]*display: flex;[\s\S]*flex-direction: column;[\s\S]*justify-content: space-between;/);
    assert.match(before, /top: var\(--ui-table-sticky-top, 2\.25rem\);[\s\S]*margin-bottom: -1rem;[\s\S]*linear-gradient\(to bottom, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-start;/);
    assert.match(after, /bottom: var\(--ui-table-sticky-bottom, 0px\);[\s\S]*margin-top: -1rem;[\s\S]*linear-gradient\(to top, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-end;/);
});

test("items view and tree ScrollFade use sibling .ui-items-view__fade-y and .ui-tree__fade-y ground-fade overlays via timeline-scope without mask-image", () => {
    const block = timelineBlock();
    const itemsFade = ".ui-items-view > [data-ui-items-host][data-ui-scroll-fade]:is(.ui-scroll-y--auto, .ui-scroll-y--always):not(:empty) + .ui-items-view__fade-y";
    const itemsBleedFade = ".ui-items-view.ui-items-view--row-bleed.ui-items-view--stack.ui-orientation--vertical:is([data-ui-selection='one'], [data-ui-selection='many'], .ui-items-view--row-hover) > [data-ui-items-host][data-ui-scroll-fade]:is(.ui-scroll-y--auto, .ui-scroll-y--always):not(:empty) + .ui-items-view__fade-y";
    const treeFade = ".ui-tree > .ui-tree__host[data-ui-scroll-fade]:is(.ui-scroll-y--auto, .ui-scroll-y--always):not(:empty) + .ui-tree__fade-y";

    assert.match(declarations(css, ".ui-items-view__fade-y"), /display: none;/);
    assert.match(declarations(css, ".ui-tree__fade-y"), /display: none;/);
    assert.match(declarations(block, ".ui-items-view"), /timeline-scope: --ui-items-y;/);
    assert.match(declarations(block, ".ui-items-view > [data-ui-items-host][data-ui-scroll-fade]:is(.ui-scroll-y--auto, .ui-scroll-y--always)"), /scroll-timeline: --ui-items-y y;/);
    assert.match(declarations(block, itemsFade), /position: absolute;[\s\S]*inset: 0;[\s\S]*overflow: hidden;[\s\S]*pointer-events: none;/);
    assert.match(declarations(block, `${itemsFade}::before`), /inset-block-start: 0;[\s\S]*linear-gradient\(to bottom, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-start;[\s\S]*animation-range: 0px 1rem;/);
    assert.match(declarations(block, `${itemsFade}::after`), /inset-block-end: 0;[\s\S]*linear-gradient\(to top, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-end;[\s\S]*animation-range: calc\(100% - 1rem\) 100%;/);
    assert.match(declarations(block, itemsBleedFade), /inset-inline: -0\.5rem;/);

    assert.match(declarations(block, ".ui-tree"), /timeline-scope: --ui-tree-y;/);
    assert.match(declarations(block, ".ui-tree > .ui-tree__host[data-ui-scroll-fade]:is(.ui-scroll-y--auto, .ui-scroll-y--always)"), /scroll-timeline: --ui-tree-y y;/);
    assert.match(declarations(block, treeFade), /position: absolute;[\s\S]*inset: 0;[\s\S]*overflow: hidden;[\s\S]*pointer-events: none;/);
    assert.match(declarations(block, `${treeFade}::before`), /inset-block-start: 0;[\s\S]*linear-gradient\(to bottom, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-start;/);
    assert.match(declarations(block, `${treeFade}::after`), /inset-block-end: 0;[\s\S]*linear-gradient\(to top, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-end;/);
});

test("less motion leaves scroll-timeline fades on the scroll's own length, as a strip's fade", () => {
    assert.match(css, /\.ui-button-group,\s*\.ui-scroll\[data-ui-scroll-fade\],\s*\.ui-table > \.ui-table__scroll::before,\s*\.ui-table > \.ui-table__scroll::after,\s*\.ui-table > \.ui-table__scroll > \.ui-table__fade-y::before,\s*\.ui-table > \.ui-table__scroll > \.ui-table__fade-y::after,\s*\.ui-items-view > \.ui-items-view__fade-y::before,\s*\.ui-items-view > \.ui-items-view__fade-y::after,\s*\.ui-tree > \.ui-tree__fade-y::before,\s*\.ui-tree > \.ui-tree__fade-y::after \{\s*animation-duration: auto !important;\s*\}\s*\.ui-select__popup::before,[\s\S]*?\[data-ui-sheet\]\[popover\] > \.ui-sheet__handle::after \{\s*animation-duration: auto !important;/);
});

test("a button group wears mask-image: none at rest so fitting strips keep ClearType subpixel AA, activating its fade mask only while scroll(self inline) runs", () => {
    assert.match(css, /@supports \(animation-timeline: scroll\(\)\) \{\s*\.ui-button-group \{\s*mask-image: none;[\s\S]*?animation-name: ui-strip-fade-mask, ui-strip-fade-start, ui-strip-fade-end;[\s\S]*?animation-composition: replace, add, add;[\s\S]*?animation-timeline: scroll\(self inline\);/);
    assert.match(css, /@keyframes ui-strip-fade-mask \{\s*from,\s*to \{\s*mask-image:/);
});

test("dropdown lists, popup menus, and panel popups declare a vertical scroll timeline and sticky 1rem top/bottom ground fades", () => {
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
        ".ui-pager__sizes",
        ".ui-flyout__content",
        ".ui-color-input__popup",
        ".ui-temporal-input__popup"
    ])
        assert.match(declarations(block, scroller), /scroll-timeline: --ui-popup-y y;/, scroller);

    assert.doesNotMatch(css, /--ui-color-shadow\) 64%/, "dark shadow scroll smudges are removed from popups and sheets");

    const selectPadBefore = declarations(block, ".ui-select__popup:where(:not([data-ui-sheet], .ui-search > *)):not(:empty)");
    const selectPadAfter = declarations(block, ".ui-select__popup:where(:not([data-ui-sheet], .ui-search > *, [data-ui-triggers][data-ui-search-waiting]:not([data-ui-input-prefix-icon]) > *)):not(:empty)");
    const selectLayers = declarations(block, ".ui-select__popup:where(:not([data-ui-sheet], .ui-search > *)):not(:empty)::before,\n.ui-select__popup:where(:not([data-ui-sheet], .ui-search > *, [data-ui-triggers][data-ui-search-waiting]:not([data-ui-input-prefix-icon]) > *)):not(:empty)::after");
    const selectBefore = declarations(block, ".ui-select__popup:where(:not([data-ui-sheet], .ui-search > *)):not(:empty)::before");
    const selectAfter = declarations(block, ".ui-select__popup:where(:not([data-ui-sheet], .ui-search > *, [data-ui-triggers][data-ui-search-waiting]:not([data-ui-input-prefix-icon]) > *)):not(:empty)::after");

    assert.match(selectPadBefore, /padding-top: 0;/);
    assert.match(selectPadAfter, /padding-bottom: 0;/);
    assert.match(selectLayers, /height: 1rem;/);
    assert.match(selectBefore, /top: 0;[\s\S]*margin-bottom: calc\(-0\.75rem - var\(--ui-popup-fade-gap, 0px\)\);[\s\S]*linear-gradient\(to bottom, var\(--ui-ground, var\(--ui-popup-ground, var\(--ui-popup-base, var\(--ui-color-background\)\)\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-start;[\s\S]*animation-range: 0px 1rem;/);
    assert.match(selectAfter, /bottom: 0;[\s\S]*margin-top: calc\(-0\.75rem - var\(--ui-popup-fade-gap, 0px\)\);[\s\S]*linear-gradient\(to top, var\(--ui-ground, var\(--ui-popup-ground, var\(--ui-popup-base, var\(--ui-color-background\)\)\)\), transparent\);[\s\S]*animation-name: ui-scroll-edge-end;[\s\S]*animation-range: calc\(100% - 1rem\) 100%;/);

    const flyoutGrid = declarations(block, ".ui-flyout__content:where(:not([data-ui-sheet])):not(:empty)");
    const flyoutBefore = declarations(block, ".ui-flyout__content:where(:not([data-ui-sheet])):not(:empty)::before");
    const flyoutAfter = declarations(block, ".ui-flyout__content:where(:not([data-ui-sheet])):not(:empty)::after");

    assert.match(flyoutGrid, /grid-template-rows: 0\.75rem auto 0\.75rem;/);
    assert.match(flyoutBefore, /grid-row: 1 \/ -1;\s*align-self: start;\s*margin-block: 0;/);
    assert.match(flyoutAfter, /grid-row: 1 \/ -1;\s*align-self: end;\s*margin-block: 0;/);
});

test("ScrollContainer vertical scrollers (.ui-scroll) with ScrollFade keep mask-image: none at rest and preserve 1px frame borders via border-box XOR padding-box masks", () => {
    const block = timelineBlock();
    const faded = declarations(block, ".ui-scroll[data-ui-scroll-fade]:is(.ui-scroll-y--auto, .ui-scroll-y--always)");

    assert.match(faded, /mask-image: none, none, none, none;/);
    assert.match(faded, /mask-clip: border-box, padding-box, padding-box, padding-box;/);
    assert.match(faded, /mask-origin: border-box, padding-box, padding-box, padding-box;/);
    assert.match(faded, /mask-composite: exclude, exclude, intersect, add;/);
    assert.match(faded, /animation-name: ui-scroll-fade-mask, ui-scroll-fade-start, ui-scroll-fade-end;/);
    assert.match(faded, /animation-composition: replace, add, add;/);
    assert.match(faded, /animation-timeline: scroll\(self block\);/);
    assert.match(faded, /animation-range: normal, 0px 1rem, calc\(100% - 1rem\) 100%;/);
    assert.match(css, /@keyframes ui-scroll-fade-mask \{\s*from,\s*to \{\s*mask-image:\s*linear-gradient\(#000, #000\),\s*linear-gradient\(#000, #000\),/);
});

test("a dialog preset's stack fits the dialog's max-height and lets its scroll container take the remaining height", () => {
    const minHeightZero = "min-height: var\\(--ui-min-height-xxl, var\\(--ui-min-height-xl, var\\(--ui-min-height-md, var\\(--ui-min-height-sm, var\\(--ui-min-height, 0\\)\\)\\)\\)\\);";
    assert.match(css, new RegExp(`\\.ui-dialog__surface > \\.ui-container \\{\\s*${minHeightZero}\\s*overflow-clip-margin: 8px;\\s*\\}`));
    assert.match(css, new RegExp(`\\.ui-dialog__surface > \\.ui-stack-panel \\{\\s*${minHeightZero}\\s*overflow-clip-margin: 8px;\\s*\\}`));
    assert.match(css, new RegExp(`\\.ui-dialog__surface > \\.ui-stack-panel > \\.ui-scroll \\{\\s*flex: 0 1 auto;\\s*${minHeightZero}[\\s\\S]*?\\}`));
});

test("an expander's header action is positioned out of the header's height flow and centres on any header height", () => {
    assert.match(css, /\.ui-expander\[open\]::details-content \{[\s\S]*?content-visibility 0s allow-discrete;/);
});
