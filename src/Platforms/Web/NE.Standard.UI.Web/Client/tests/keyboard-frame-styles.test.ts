// Unified pointer hover and keyboard focus: under `forced-colors: none`, keyboard focus draws no separate 2px outline frame and instead
// lights rows, tiles, expanders, tabs, and pressable controls with the exact same surface wash and 2nd-degree text brightness as hover.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** Every rule's declarations whose selector list holds `selector`, joined. */
function rules(selector: string): string {
    let found = "";

    for (const match of css.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
        if (match[1].split(/,(?![^(]*\))/).some(part => part.trim() === selector))
            found += match[2];
    }

    return found;
}

test("a tree row takes the hover wash and no outline while the keyboard is on it", () => {
    const row = rules(".ui-tree:focus:not([data-ui-pointer-focus]) > [data-ui-items-host] > .ui-tree__row[data-ui-row-focus]:not([data-ui-selected])");

    assert.match(row, /background-color: var\(--ui-wash-hover\);/);
    assert.doesNotMatch(row, /outline: 2px solid/);
});

test("a list's, a table's and a key-value list's row holds the focus itself: the wash is on its own focus, its ring off", () => {
    const focus = ":focus:not([data-ui-pointer-focus])";
    const hosts = [
        [".ui-items-view[role=\"list\"]:not(.ui-items-view--wrap)", ".ui-items-view__item", ""],
        [".ui-key-value-action", ".ui-key-value-action__row", ""],
        [".ui-table[role=\"table\"]", ".ui-table__row", ".ui-table__scroll > "]
    ];

    for (const [host, row, via] of hosts) {
        const path = `${host} > ${via}[data-ui-items-host] > ${row}`;
        const cursor = rules(`${path}[data-ui-row-focus]${focus}:not([data-ui-selected])`);

        assert.match(cursor, /background-color: var\(--ui-wash-hover\);/, row);
        assert.doesNotMatch(cursor, /outline: 2px solid/, row);
        assert.match(rules(`${path}[data-ui-row-focus]${focus}[data-ui-selected]`), /--ui-row-cursor-wash: var\(--ui-wash-hover\);/, row);
        assert.match(rules(`${path}:focus`), /outline: none;/, row);
        assert.match(rules(`${host}:focus-within > ${via}[data-ui-items-host] > ${row}`), /transition:/, row);
        assert.equal(rules(`${host}${focus} > ${via}[data-ui-items-host] > ${row}[data-ui-row-focus]:not([data-ui-selected])`), "", `${host}'s root still lights the row`);
    }

    // A listbox, a grid and a tree keep the focus on the root, which names the row.
    assert.match(rules(`.ui-items-view:not([role="list"])${focus} > [data-ui-items-host] > .ui-items-view__item[data-ui-row-focus]:not([data-ui-selected])`), /background-color: var\(--ui-wash-hover\);/);
    assert.match(rules(`.ui-table[role="grid"]${focus} > .ui-table__scroll > [data-ui-items-host] > .ui-table__row[data-ui-row-focus] > [data-ui-cell-focus]`), /background-image: linear-gradient\(var\(--ui-wash-hover\), var\(--ui-wash-hover\)\);/);
});

test("a wrap list's tile holds the focus itself, its row being display: contents: the washes and no ring of its own are the tile's", () => {
    const focus = ":focus:not([data-ui-pointer-focus])";
    const tile = rules(`.ui-items-view--wrap[role="list"] > [data-ui-items-host] > .ui-items-view__item[data-ui-row-focus] > [data-ui-id]${focus}`);

    assert.match(tile, /--ui-row-wash: var\(--ui-wash-hover\);/);
    assert.match(tile, /--ui-row-cursor-wash: var\(--ui-wash-hover\);/);
    assert.match(tile, /outline: none;/);
    assert.match(rules(`.ui-items-view--wrap[role="list"] > [data-ui-items-host] > .ui-items-view__item > [data-ui-id]:focus`), /outline: none;/);
    // A wrap listbox keeps the focus on its root, which lights the tile.
    assert.match(rules(`.ui-items-view--wrap:not([role="list"])${focus} > [data-ui-items-host] > .ui-items-view__item[data-ui-row-focus] > [data-ui-id]`), /--ui-row-wash: var\(--ui-wash-hover\);/);
    assert.doesNotMatch(css, /\.ui-items-view--wrap:focus/, "a wrap list's root never lights a tile");
});

test("a pinned table's focused row keeps its layer above its pinned cells", () => {
    const row = ".ui-table.ui-table--pinned[role=\"table\"] > .ui-table__scroll > [data-ui-items-host] > .ui-table__row[data-ui-row-focus]:focus:not([data-ui-pointer-focus])";

    assert.match(rules(row), /position: relative;/);
    assert.match(rules(`${row}::after`), /outline: inherit;/);
});

test("a quiet expander's header stands flush with its content and answers hover and keyboard focus in its ink alone", () => {
    const header = rules(".ui-expander--quiet > .ui-expander__header");

    assert.match(header, /width: fit-content;/);
    assert.match(header, /max-width: 100%;/);
    assert.match(header, /padding: 0;/);
    assert.doesNotMatch(header, /margin:/);
    assert.doesNotMatch(header, /border-radius:/);
    assert.match(rules(".ui-expander--quiet > .ui-expander__header > .ui-expander__chevron"), /margin-left: 0;/);
    assert.match(css, /\.ui-expander--quiet:not\(\.ui-disabled\):not\(\.ui-loading\):not\(:disabled\):where\(:not\(\[data-ui-popup-hover\]\)\) > \.ui-expander__header:focus-visible:not\(\[data-ui-pointer-focus\]\) \{\s*color: var\(--ui-faint-base, var\(--ui-color-on-surface\)\);\s*\}/);
    assert.doesNotMatch(css, /(?:^|\n)\s*\.ui-expander--quiet[^{}]*> \.ui-expander__header:(?:hover|active|focus-visible)[^{}]*\{[^{}]*background-color:/);
});

test("a component that clips its children leaves an outside focus ring its reach in forced colours", () => {
    assert.match(css, /:where\(\.ui-container, \.ui-pane-container, \.ui-stack-panel, \.ui-wrap-panel, \.ui-surface, \.ui-card, \.ui-expander, \.ui-accordion, \.ui-key-value-action, \.ui-button:not\(\.ui-tab-caption\)\)\[data-ui-id\] \{\s*overflow: clip;/);
    assert.match(css, /\[data-ui-id\]\[data-ui-clip-reach="contour"\]:not\(\[data-ui-has-border\], \[data-ui-has-surface-color\], \[data-ui-surface-image\]\) \{\s*overflow-clip-margin: 8px;/);
    assert.match(rules(".ui-expander--quiet[data-ui-id]"), /overflow-clip-margin: 0\.5rem;/);
    assert.match(rules(".ui-expander.ui-expander--quiet"), /border-radius: var\(--ui-border-radius-xxl, .*, 0\)+;/);
    assert.match(rules(".ui-items-view__host.ui-scroll-x--disabled.ui-scroll-y--disabled"), /overflow: clip;\s*overflow-clip-margin: 8px;/);
    assert.match(rules(".ui-dialog__surface > .ui-container"), /overflow-clip-margin: 8px;/);
    assert.match(rules(".ui-dialog__surface > .ui-stack-panel"), /overflow-clip-margin: 8px;/);
    assert.match(rules(".ui-dialog__surface > .ui-stack-panel > .ui-scroll"), /--ui-fill-margin-x: var\(--ui-margin-x-xxl, .*, -16px\)+;\s*--ui-fill-margin-y: var\(--ui-margin-y-xxl, .*, -4px\)+;\s*margin: var\(--ui-margin-xxl, .*, -2px -8px\)+;\s*padding: var\(--ui-padding-xxl, .*, 2px max\(var\(--ui-scroll-room-right\), 8px\) max\(var\(--ui-scroll-room-x\), 2px\) 8px\)+;/);
});

test("a tab's caption and a panel's pin answer keyboard focus with the same wash and ink as pointer hover", () => {
    assert.match(rules(".ui-tab-caption::after"), /bottom: -1px;\s*left: 0;\s*height: 2px;/);
    assert.doesNotMatch(css, /\.ui-tab-item__caption:(?:hover|active)(?::not\([^)]*\))? \{\s*background:/);
    assert.match(css, /\.ui-collapsible__toggle:hover,\s*\.ui-collapsible__pin:hover \{\s*color: var\(--ui-faint-base, var\(--ui-color-on-surface\)\);/);
    assert.doesNotMatch(css, /\.ui-notification__close[^{}]*\{[^{}]*opacity/);
});

test("a file or image picker's trigger and add tile answer keyboard focus with the same ink or wash as pointer hover and no ring", () => {
    const filePickFocus = rules(".ui-file-input__pick:not(:disabled, [aria-disabled='true']):focus-visible:not([data-ui-pointer-focus])");
    const filePickWithin = rules(".ui-file-input:not(.ui-disabled):not(.ui-readonly):not([data-ui-select-locked]) > .ui-file-input__row[data-ui-focus-within='keyboard'] > .ui-file-input__pick:not(:disabled, [aria-disabled='true'])");
    const filePickFrame = rules(".ui-file-input__pick:focus-visible:not([data-ui-pointer-focus])");
    const imagePickFocus = rules(".ui-image-input:not(.ui-disabled):not(.ui-readonly):not([data-ui-select-locked]) > .ui-image-input__surface:not(.ui-loading):focus-visible:not([data-ui-pointer-focus]) > .ui-image-input__pick");
    const imageAddHover = rules(".ui-image-input:not(.ui-disabled):not(.ui-readonly):not([data-ui-select-locked]) .ui-image-input__add:hover");
    const imageAddFocus = rules(".ui-image-input:not(.ui-disabled):not(.ui-readonly):not([data-ui-select-locked]) .ui-image-input__add:focus-visible:not([data-ui-pointer-focus])");

    assert.match(filePickFocus, /color: var\(--ui-color-on-surface\);/);
    assert.match(filePickWithin, /color: var\(--ui-color-on-surface\);/);
    assert.match(filePickFrame, /outline: none;/);
    assert.match(imagePickFocus, /color: var\(--ui-color-on-surface\);/);
    assert.match(imageAddHover, /background: var\(--ui-wash-hover\);/);
    assert.match(imageAddFocus, /background: var\(--ui-wash-hover\);/);
    assert.match(imageAddFocus, /outline: none;/);
});
