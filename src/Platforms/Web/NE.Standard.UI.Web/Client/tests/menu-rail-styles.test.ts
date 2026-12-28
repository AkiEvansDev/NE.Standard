// A folded menu and a rail read back from the compiled stylesheet: a folded entry keeps its title for a screen reader and its badge
// on the icon's corner, an empty badge title is a dot, and a rail stands its entries icon over label, filling the current one's icon.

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

const collapsedEntry = ".ui-menu[data-ui-collapsed]:not([data-ui-folding], .ui-menu--rail) .ui-menu-item:not([data-ui-menu-flyout] *)";
const railEntry = ".ui-menu--rail > .ui-menu__host > .ui-menu__item > .ui-menu-item";
const railAnyEntry = ":is(.ui-menu--rail > .ui-menu__host, .ui-menu--rail > .ui-menu__footer > .ui-menu__host) > .ui-menu__item > .ui-menu-item";
const header = " > .ui-button__content > .ui-text__body > .ui-text__header";
const dot = ".ui-text__badge[data-ui-badge-set]:not([data-ui-badge-title], [data-ui-badge-icon])";

test("a folded entry's words leave the eye but not a screen reader, and its body stays for the badge", () => {
    assert.doesNotMatch(css, /\.ui-menu-item > \.ui-button__content > \.ui-text__body \{\s*display: none;/, "the body, badge and all, is gone again");
    // An entry with an icon; one without stands its title's first letter there (menu-collapsed-letter-styles.test.ts).
    assert.match(declarations(`${collapsedEntry}[data-ui-text-icon]${header} > .ui-text__title`) ?? "", /clip: rect\(0, 0, 0, 0\);/, "the title is not visually hidden");
    assert.match(declarations(`${collapsedEntry} > .ui-button__content > .ui-text__body > .ui-text__description`) ?? "", /display: none;/);
    assert.match(declarations(`${collapsedEntry}.ui-button > .ui-button__content.ui-text > .ui-text__body`) ?? "", /width: 0;/, "the empty body's header gap pushes the glyph aside");
    assert.match(declarations(`${collapsedEntry}.ui-button > .ui-button__content.ui-text > .ui-text__body > .ui-text__header`) ?? "", /display: flex;\s*column-gap: 0;/, "trailing-badge button grid widens a collapsed entry by its 0.5em column gap");
    assert.match(declarations(".ui-menu[data-ui-collapsed]:not([data-ui-folding], .ui-menu--rail) .ui-menu__item > .ui-menu-item.ui-button:not([data-ui-menu-flyout] *) > .ui-text") ?? "", /min-block-size: 1lh;/, "a folded entry is shorter than open, so the rail's icons move up at the end of the fold");
});

test("a folded entry's and a rail entry's badge stands on the icon's corner, an empty text as a dot", () => {
    const corner = `:is(${collapsedEntry}, ${railAnyEntry})${header} > .ui-text__badge`;

    assert.match(declarations(corner) ?? "", /position: absolute;[\s\S]*max-width: none;/);
    assert.match(declarations(`${collapsedEntry}${header} > .ui-text__badge`) ?? "", /inset-inline-end: 0;/, "a folded entry clips, so its badge is held to its end");
    assert.match(declarations(`${railEntry}${header} > .ui-text__badge`) ?? "", /inset-inline-start: calc\(50% \+ var\(--ui-menu-rail-glyph\) \/ 2 - 0\.5rem\);/);
    assert.match(declarations(`:is(${collapsedEntry}, ${railAnyEntry})${header} > ${dot}`) ?? "", /display: inline-flex;[\s\S]*width: 0\.5rem;/);
    assert.match(declarations(`:where(:is(${collapsedEntry}, ${railAnyEntry})${header} > ${dot})`) ?? "", /background-color: var\(--ui-color-primary\);/, "a dot with no style has no ground");
});

test("a rail's groups never unfold inline and its captions are rules, as a folded menu's", () => {
    const folded = ".ui-menu:is([data-ui-collapsed]:not([data-ui-folding], .ui-menu--rail), .ui-menu--rail)";

    assert.match(declarations(`${folded} .ui-menu__submenu:not([data-ui-menu-flyout])`) ?? "", /display: none;/);
    assert.match(declarations(`${folded} [data-ui-menu-group] > .ui-menu-item::after`) ?? "", /display: none;/);
    assert.match(declarations(`${folded} .ui-menu-header:not([data-ui-menu-flyout] *)`) ?? "", /border-top: 1px solid/);
});

test("a rail's rule and caption are a line, not an entry's slot with the line on top", () => {
    assert.match(declarations(railEntry) ?? "", /min-height: var\([^;]*var\(--ui-menu-rail-entry-height\)\)/);
    assert.match(declarations(".ui-menu-separator") ?? "", /min-height: [^;]*, 0\)+;/);
});

test("a rail is narrow and its entries stand icon over a one-line label, the current one's icon filled", () => {
    const railHeader = ".ui-menu.ui-menu--rail > .ui-menu__host > .ui-menu__item > .ui-menu-item.ui-button > .ui-button__content.ui-text > .ui-text__body > .ui-text__header";

    assert.match(declarations(".ui-menu--rail.ui-orientation--vertical") ?? "", /width: var\(--ui-width-xxl, [^;]*var\(--ui-menu-rail-width\)\)/, "the rail's width is not the authored Width's fallback");
    assert.match(declarations(railEntry) ?? "", /flex-direction: column;/);
    assert.match(declarations(`${railEntry} > .ui-button__content`) ?? "", /display: flex;\s*flex-direction: column;\s*align-items: center;/);
    assert.match(declarations(railHeader) ?? "", /display: flex;\s*justify-content: center;/, "trailing-badge button grid shifts a badged rail label off centre");
    assert.match(declarations(`${railEntry} > .ui-button__content > .ui-text__body > .ui-text__description`) ?? "", /display: none;/);
    assert.match(declarations(`${railEntry}.ui-menu-item--selected > .ui-button__content > .ui-text__icon::before`) ?? "", /--ui-icon-fill: 1;/);
});

test("a rail's size sets its measures: Medium unless it says otherwise, Large the 72 px column, Small 48 px squares", () => {
    const medium = declarations(".ui-menu--rail") ?? "";
    const large = declarations(".ui-menu--rail.ui-menu--large") ?? "";
    const small = declarations(".ui-menu--rail.ui-menu--small") ?? "";

    assert.match(medium, /--ui-menu-rail-width: 3\.75rem;[\s\S]*--ui-menu-rail-glyph: 1\.25rem;[\s\S]*--ui-menu-rail-label-size: var\(--ui-text-overline-font-size\);[\s\S]*--ui-menu-bar-entry-width: 3\.5rem;/);
    assert.match(large, /--ui-menu-rail-width: 4\.5rem;[\s\S]*--ui-menu-rail-glyph: 1\.5rem;[\s\S]*--ui-menu-rail-label-size: var\(--ui-text-caption-font-size\);[\s\S]*--ui-menu-bar-entry-width: 4rem;/);
    assert.match(small, /--ui-menu-rail-width: 3rem;[\s\S]*--ui-menu-rail-entry-height: 3rem;[\s\S]*--ui-menu-bar-entry-width: 3rem;/);

    assert.match(declarations(railEntry) ?? "", /min-height: var\(--ui-min-height-xxl, [^;]*var\(--ui-menu-rail-entry-height\)\)/);
    assert.match(declarations(`${railEntry} > .ui-button__content > .ui-text__icon:not(.ui-icon-size--small, .ui-icon-size--medium, .ui-icon-size--large)`) ?? "", /font-size: var\(--ui-menu-rail-glyph\);/);
    assert.match(declarations(`${railEntry} > .ui-button__content.ui-text-type--body`) ?? "", /font-size: var\(--ui-menu-rail-label-size\);/);
});

test("a small rail's label leaves the eye but stays the entry's name, and its tooltip", () => {
    const title = ".ui-menu--rail.ui-menu--small > .ui-menu__host > .ui-menu__item > .ui-menu-item > .ui-button__content > .ui-text__body > .ui-text__header > .ui-text__title";

    assert.match(declarations(title) ?? "", /position: absolute;[\s\S]*clip: rect\(0, 0, 0, 0\);/);
});

test("a rail's entries stand edge to edge, square slices with no rounded hover to set apart", () => {
    assert.match(declarations(".ui-menu--rail.ui-orientation--vertical > .ui-menu__host") ?? "", /gap: var\(--ui-menu-spacing-xxl, [^;]*var\(--ui-menu-spacing, 0\)\)/);
    assert.match(declarations(".ui-menu--rail.ui-orientation--horizontal > .ui-menu__host") ?? "", /gap: var\(--ui-menu-spacing-xxl, [^;]*var\(--ui-menu-spacing, 0\)\)/);
    assert.match(declarations(railEntry) ?? "", /--ui-menu-entry-tl: 0;\s*--ui-menu-entry-tr: 0;\s*--ui-menu-entry-br: 0;\s*--ui-menu-entry-bl: 0;/);
});

test("a rail hides the switch and toggle row it keeps for its drawer, and a side's switch leads its row", () => {
    assert.match(declarations(".ui-menu--rail > .ui-collapsible__bar,\n.ui-menu--rail > .ui-collapsible__toggle") ?? "", /display: none;/);
    assert.match(declarations(".ui-collapsible:is(.ui-side--left, .ui-side--right) > .ui-collapsible__bar > .ui-collapsible__toggle") ?? "", /order: -1;/, "the switch leads its row in a column as in a drawer");
    assert.match(declarations(".ui-side--left > .ui-collapsible__toggle") ?? "", /align-self: flex-start;/, "a switch alone stands on the edge it leads a row from");
    assert.match(declarations(".ui-side--right > .ui-collapsible__toggle") ?? "", /align-self: flex-end;/);
    assert.doesNotMatch(css, /\[data-ui-region="left-side"\] \.ui-collapsible\.ui-side--left > \.ui-collapsible__toggle/, "a drawer needs no rule of its own for it");
    assert.match(declarations(".ui-menu[data-ui-menu-search] > .ui-collapsible__bar > .ui-collapsible__bar-content .ui-text-input__row") ?? "", /padding-inline/, "only a search's glyph is inset to the glyph column");
});
