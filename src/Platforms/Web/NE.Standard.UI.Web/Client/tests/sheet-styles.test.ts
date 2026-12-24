// A phone's sheet as the compiled stylesheet draws it: along the bottom at the screen's width, three quarters of it high at most,
// sliding up out of its popover and down into it, a nested list sliding in from the side; its handle, and a dialog's bottom sheet
// rounded as it is, and wearing the same handle and following the same drag where the viewer may dismiss it; a non-modal dialog's
// layer, which lets a press beside its panel through to the page.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** The body of the first rule whose selector list is exactly `selector`. */
function rule(selector: string): string {
    const start = css.indexOf(`\n${selector} {`);

    assert.ok(start >= 0, `no rule for ${selector}`);

    return css.slice(start + selector.length + 3, css.indexOf("\n}", start));
}

test("a sheet lies along the bottom at the screen's width, three quarters of it high at most, and slides", () => {
    const sheet = rule("[data-ui-sheet][popover]");

    assert.match(sheet, /inset: auto 0 0;/);
    assert.match(sheet, /max-width: none;/);
    assert.match(sheet, /max-height: 75dvh;/);
    assert.match(sheet, /transform: translateY\(100%\);/);
    assert.match(sheet, /env\(safe-area-inset-bottom\)/);
    assert.match(rule("[data-ui-sheet][popover]:popover-open"), /transform: translateY\(var\(--ui-sheet-drag, 0px\)\);/);
    assert.match(rule("[data-ui-sheet=\"nested\"][popover]"), /transform: translateX\(100%\);/);
    assert.match(rule("[data-ui-sheet][popover]:popover-open[data-ui-sheet-dragging]"), /transition: none;/);
});

test("the sheet's stylesheet comes after every list popup's, so its rule outweighs their placement", () => {
    for (const list of [".ui-context-menu {", ".ui-select__popup {", ".ui-pager .ui-pager__sizes {", ".ui-menu__submenu[data-ui-menu-flyout] {"])
        assert.ok(css.indexOf(list) < css.indexOf("\n[data-ui-sheet][popover] {"), `${list} comes after the sheet's rule`);
});

test("a dialog's bottom sheet the viewer may dismiss wears the handle and follows the drag", () => {
    const surface = ".ui-dialog[data-ui-dialog-placement=\"bottom\"]:is([data-ui-dialog-close-backdrop], [data-ui-dialog-close-escape]) > .ui-dialog__surface";

    assert.match(rule(surface), /transform: translateY\(var\(--ui-sheet-drag, 0px\)\);/);
    assert.match(rule(`${surface}::before`), /width: 2rem;/);
    assert.match(rule("[data-ui-sheet][popover] > .ui-sheet__handle::before"), /width: 2rem;/);
    assert.match(rule("[data-ui-sheet][popover] > .ui-sheet__handle"), /background: var\(--ui-ground, var\(--ui-color-background\)\);/);
    assert.doesNotMatch(rule(".ui-dialog[hidden]"), /content-visibility:/, "content-visibility: hidden without allow-discrete cuts off dialog exit transitions");
});

test("a dialog's bottom sheet rounds its top corners as a list's sheet does; a sheet against another edge stays square", () => {
    const corners = /border-radius: var\(--ui-radius-card\) var\(--ui-radius-card\) 0 0;/;
    const edgeBorder = (side: string): RegExp => new RegExp(`border-${side}: var\\(--ui-border-width, 1px\\) solid var\\(--ui-color-border\\);`);

    assert.match(rule("[data-ui-sheet][popover]"), corners);
    assert.match(rule(".ui-dialog[data-ui-dialog-placement=\"bottom\"] > .ui-dialog__surface"), corners);
    assert.match(rule(".ui-dialog[data-ui-dialog-placement] > .ui-dialog__surface"), /border: none;/);
    assert.match(rule(".ui-dialog[data-ui-dialog-placement] > .ui-dialog__surface"), /border-radius: 0;/);
    assert.match(rule(".ui-dialog[data-ui-dialog-placement=\"left\"] > .ui-dialog__surface"), edgeBorder("right"));
    assert.match(rule(".ui-dialog[data-ui-dialog-placement=\"right\"] > .ui-dialog__surface"), edgeBorder("left"));
    assert.match(rule(".ui-dialog[data-ui-dialog-placement=\"top\"] > .ui-dialog__surface"), edgeBorder("bottom"));
    assert.match(rule(".ui-dialog[data-ui-dialog-placement=\"bottom\"] > .ui-dialog__surface"), edgeBorder("top"));
    assert.ok(css.indexOf("\n.ui-dialog[data-ui-dialog-placement] > .ui-dialog__surface {") < css.indexOf("\n.ui-dialog[data-ui-dialog-placement=\"bottom\"] > .ui-dialog__surface {"), "the bottom sheet's corners come after every edge's square ones");
});

test("a non-modal dialog takes a press on its panel alone, so the page beside it keeps working", () => {
    assert.match(rule(".ui-dialog:not([data-ui-dialog-modal])"), /pointer-events: none;/);
    assert.match(rule(".ui-dialog:not([data-ui-dialog-modal], [hidden]) > .ui-dialog__surface"), /pointer-events: auto;/);
    assert.doesNotMatch(rule(".ui-dialog__backdrop"), /pointer-events/);
});

test("bottom sheets sit on the page background with a 1px top border, while locked selects dim their value and chevron instead of hiding the chevron", () => {
    const sheet = rule("[data-ui-sheet][popover]");
    const bottomDialog = rule(".ui-dialog[data-ui-dialog-placement=\"bottom\"] > .ui-dialog__surface:not([data-ui-dialog-surface])");
    const lockedParts = rule([
        ".ui-select[data-ui-select-locked] > .ui-select__trigger > .ui-select__trigger-content",
        ".ui-select[data-ui-select-locked] > .ui-select__trigger > .ui-select__placeholder",
        ".ui-select[data-ui-select-locked] > .ui-select__trigger > .ui-select__chevron"
    ].join(",\n"));

    assert.match(sheet, /background: var\(--ui-color-background\);/);
    assert.match(sheet, /border-top: var\(--ui-border-width, 1px\) solid var\(--ui-color-border\);/);
    assert.match(bottomDialog, /background: var\(--ui-color-background\);/);
    assert.match(lockedParts, /opacity: var\(--ui-disabled-opacity\);/);
    assert.doesNotMatch(css, /\.ui-select\[data-ui-select-locked\] > \.ui-select__trigger > \.ui-select__chevron \{\s*display: none;/);
});

test("a phone search sheet pins its search field at finger height above the scrolling listbox and resets --ui-text-glyph", () => {
    assert.match(css, /\[data-ui-sheet\]\[popover\] \{[^}]*--ui-text-glyph: 1rem;/);
    assert.match(rule(".ui-search > .ui-select__popup[data-ui-sheet][popover]"), /overflow: hidden;/);
    assert.match(rule(".ui-search > .ui-select__popup[data-ui-sheet][popover] > .ui-select__list"), /env\(safe-area-inset-bottom\)/);
    assert.match(rule(".ui-search > .ui-select__popup[data-ui-sheet][popover] > .ui-search__head > .ui-search__field"), /min-height: 2\.5rem;/);
    assert.match(rule(".ui-search > .ui-select__popup[data-ui-sheet][popover] > .ui-search__head .ui-search__glyph"), /font-size: 1rem;/);
    assert.match(rule(".ui-flyout__content[data-ui-sheet][popover] > .ui-sheet__handle"), /grid-row: 1 \/ -1;\s*align-self: start;/);
    assert.match(rule(".ui-flyout__content[data-ui-sheet][popover] > :not(.ui-sheet__handle, .ui-sheet__back, .ui-surface-loader, template)"), /grid-row-start: calc\(/);
    assert.match(css, /\[data-ui-sheet\]\[popover\]:where\(:not\(\.ui-search > \*\)\) > \.ui-sheet__handle::after \{[\s\S]*?height: 1rem;[\s\S]*?linear-gradient\(to bottom, var\(--ui-ground, var\(--ui-color-background\)\), transparent\);[\s\S]*?animation-name: ui-scroll-edge-start;/);
    assert.match(css, /\[data-ui-sheet\]\[popover\]:where\(:not\(\.ui-search > \*\)\):not\(:empty\)::after \{[\s\S]*?height: calc\(1rem \+ env\(safe-area-inset-bottom, 0px\)\);[\s\S]*?linear-gradient\(to top, var\(--ui-ground, var\(--ui-color-background\)\) env\(safe-area-inset-bottom, 0px\), transparent\);[\s\S]*?animation-name: ui-scroll-edge-end;/);
    assert.match(css, /\.ui-flyout__content\[data-ui-sheet\]\[popover\]:not\(:empty\)::after \{\s*grid-row: 1 \/ -1;\s*align-self: end;\s*margin-top: 0;\s*\}/);
});
