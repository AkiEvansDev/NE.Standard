// Folds and marks read back from the compiled stylesheet: a fold animates the height it is given, a mark draws where it is seen,
// and a popup's owner never becomes the box a fixed popup is placed in.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** The declarations of the first rule whose selector list is exactly `selector`, or null. */
function declarations(selector: string): string | null {
    const start = css.indexOf(`\n${selector} {`);

    return start < 0 ? null : css.slice(start + selector.length + 3, css.indexOf("}", start));
}

test("a menu's inline group folds from a zero minimum, on one curve both ways, and a popup's group never folds inline", () => {
    const inlineGroup = ".ui-menu:not([data-ui-collapsed]:not([data-ui-folding]), .ui-menu--rail) [data-ui-menu-group]:not([data-ui-menu-select], :is(.ui-context-menu, .ui-split-button__menu, .ui-flyout__content, .ui-menu__submenu[data-ui-menu-flyout]) *)";
    const fold = `${inlineGroup} > .ui-menu__submenu:not([data-ui-menu-flyout])`;

    assert.match(declarations(".ui-menu__submenu") ?? "", /min-block-size: 0;/, "a flex item's automatic minimum holds the fold open");
    assert.match(declarations(fold) ?? "", /block-size 200ms cubic-bezier\(0\.4, 0, 0\.2, 1\)/, "the fold is not on @ui-motion-ease");
    assert.equal(declarations(`${inlineGroup}[data-ui-menu-open] > .ui-menu__submenu:not([data-ui-menu-flyout])`), null, "an opening group has a curve of its own");
    assert.match(declarations(`${inlineGroup} > .ui-menu-item::after`) ?? "", /transition-duration: 200ms;/, "the chevron does not turn at the fold's tempo");
});

test("an expander's air above its content is inside the fold, and ::details-content shares @ui-motion-ease both ways", () => {
    const content = declarations(".ui-expander__content") ?? "";

    assert.doesNotMatch(content, /margin/, "a margin collapses out of ::details-content and jumps at the fold's ends");
    assert.match(content, /padding: calc\(0\.75rem - 1px\) 1rem 1rem;/);
    assert.match(content, /border-top: 1px solid/, "the rule under the header comes with the content");
    assert.match(declarations(".ui-expander::details-content") ?? "", /block-size 200ms cubic-bezier\(0\.4, 0, 0\.2, 1\)/);
    assert.match(declarations(".ui-expander[open]::details-content") ?? "", /block-size 200ms cubic-bezier\(0\.4, 0, 0\.2, 1\)/);
});

test("a validation line with no words takes no room, whatever marks the field", () => {
    const shown = css.indexOf("\n.ui-invalid > .ui-validation-message,");
    const empty = css.indexOf("\n.ui-validation-message:empty {\n  display: none;");

    assert.ok(shown >= 0 && empty > shown, "the empty line's rule does not follow the rule that shows the line");
});

test("a read-only time segment fills under a key's focus only", () => {
    const lit = ".ui-temporal-input__segment:focus:is(:not([aria-readonly=\"true\"]), :focus-visible:not([data-ui-pointer-focus]))";

    assert.match(declarations(lit) ?? "", /background: var\(--ui-wash-selected\);/);
    assert.match(css, new RegExp(`\\n  ${lit.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")} \\{\\s*forced-color-adjust: none;\\s*background: Highlight;`), "forced colours fill a read-only segment");
    assert.equal(declarations(".ui-temporal-input__segment:focus"), null, "a bare focus still fills a segment");
});

test("a quiet button brightens its parts under the pointer, never the root a popup inside is placed from", () => {
    assert.doesNotMatch(css, /\.ui-button--link[^{,>]*:hover \{\s*filter: brightness/, "a Link button filters its root");
    assert.doesNotMatch(css, /\):hover,\n[^{]*\{\s*background-color: transparent;\s*filter: brightness/, "a hovered row filters a quiet button's root");
    assert.match(css, /:hover > \.ui-button__content,[\s\S]*?:hover > \.ui-language-switcher__trigger,[\s\S]*?:hover > \.ui-theme-switcher__icon \{\s*filter: brightness\(1\.25\);/, "a Link button's parts do not brighten");
    assert.doesNotMatch(css, /:hover > \.(?:ui-split-button__menu|ui-language-switcher__menu|ui-select__popup)\b/, "a button's popup menu is filtered");
});

test("a quote paragraph's line is its own box, out of the reach of a tile's wash on the root's background", () => {
    assert.doesNotMatch(declarations(".ui-paragraph--quote") ?? "", /background/, "the line is the root's background, which a wrapped tile's wash rewrites");
    assert.match(declarations(".ui-paragraph--quote:not(.ui-loading)::before") ?? "", /width: 3px;\s*background-color: var\(--ui-quote-color, var\(--ui-color-border\)\);/);
});

test("a chosen row with pinned cells draws its mark once, above them, and keeps its bottom row separator", () => {
    assert.match(declarations(".ui-table:not(.ui-table--no-separators, .ui-table--pinned) > .ui-table__scroll > [data-ui-items-host] > .ui-table__row[data-ui-selected]:not(:last-child)") ?? "", /box-shadow: var\(--ui-selected-mark, inset 0 -1px 0 color-mix\(in srgb, var\(--ui-color-border\) 75%, transparent\)\);/);
    assert.match(declarations(".ui-table.ui-table--pinned > .ui-table__scroll > [data-ui-items-host] > .ui-table__row[data-ui-selected]::after") ?? "", /z-index: 1;\s*box-shadow: var\(--ui-selected-mark, none\);/);
    assert.doesNotMatch(css, /\.ui-table \[data-ui-items-host\] > \.ui-table__row/, "a table row rule reaches a nested table's rows");
});

test("a folded panel with no switch of its own takes no room at all, and collapsed or folding panels suppress descendant visibility transitions", () => {
    assert.match(declarations(".ui-collapsible-panel.ui-collapsible--no-switch[data-ui-collapsed]") ?? "", /display: none;/, "its fill and padding stood as an empty strip");
    assert.match(declarations(".ui-collapsible-panel:is([data-ui-collapsed], [data-ui-folding]) > .ui-collapsible-panel__content") ?? "", /--ui-visibility-motion: 0s !important;/);
    assert.match(declarations(".ui-collapsible[data-ui-folding]") ?? "", /--ui-visibility-motion: 0s !important;/);
});

test("a folded right or bottom panel keeps its rail on its own edge", () => {
    const folded = ".ui-collapsible-panel:is([data-ui-collapsed], [data-ui-folding])";

    assert.match(declarations(`${folded}.ui-side--right`) ?? "", /justify-self: end;/);
    assert.match(declarations(`.ui-stack-panel.ui-orientation--vertical > ${folded}.ui-side--right`) ?? "", /align-self: flex-end;/);
    assert.match(declarations(`:not(.ui-stack-panel.ui-orientation--vertical) > ${folded}.ui-side--bottom`) ?? "", /align-self: end;/, "across a vertical stack align-self is the other axis");
});

test("a row's trailing words give way short of room, and nothing else in a stack does", () => {
    assert.match(declarations(".ui-stack-panel > [data-ui-id]") ?? "", /flex-shrink: 0;/);
    assert.match(declarations(".ui-stack-panel.ui-orientation--horizontal > .ui-content-text:last-child") ?? "", /flex-shrink: 1;/, "a caption ran under the panel's edge cut mid-letter");
});
