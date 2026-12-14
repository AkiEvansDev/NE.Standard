// Stylesheet regression checks for ColorInput swatch-only mode (#319), MultiSelect leading chip inset and unified Chips/Badges
// field geometry, and compact single-row Select*/Menu empty-state placeholders (#320).

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

function declarations(selector: string): string {
    const escaped = selector.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
    const matches = [...css.matchAll(new RegExp(`(?:^|\\n)\\s*${escaped} \\{([^}]*)\\}`, "g"))];

    assert.ok(matches.length > 0, `No rule found for selector: ${selector}`);
    return matches.map(match => match[1]).join("");
}

test("ColorInput swatch-only variant zeros inline padding, centers whole-pixel swatches, and hides text", () => {
    assert.match(declarations(".ui-color-input.ui-color-input--swatch"), /--ui-field-inset: 0px;/);

    const row = declarations(".ui-color-input.ui-color-input--swatch > .ui-color-input__row");

    assert.match(row, /justify-content: center;/);
    assert.match(row, /padding-inline: 0;/);
    assert.match(row, /gap: 0;/);

    assert.match(declarations(".ui-color-input.ui-color-input--swatch > .ui-color-input__row > :not(.ui-color-input__swatch)"), /display: none;/);
    assert.match(declarations(".ui-color-input__swatch"), /width: 1\.25rem;\s*height: 1\.25rem;/);
    assert.match(declarations(".ui-color-input:is(.ui-input--small, .ui-input--ghost:not(.ui-input--large)) .ui-color-input__swatch"), /width: 1rem;\s*height: 1rem;/);
    assert.match(declarations(".ui-color-input.ui-input--large .ui-color-input__swatch"), /width: 1\.5rem;\s*height: 1\.5rem;/);
});

test("MultiSelect narrows leading chip start inset unless underline, title-inside, prefix icon, or leading action precedes chips", () => {
    const medium = declarations(".ui-multi-select:not(.ui-input--underline, .ui-input--title-inside, [data-ui-input-prefix-icon]) > .ui-select__trigger > .ui-multi-select__chips[data-ui-select-chips]");
    const small = declarations(".ui-multi-select.ui-input--small:not(.ui-input--underline, .ui-input--title-inside, [data-ui-input-prefix-icon]) > .ui-select__trigger > .ui-multi-select__chips[data-ui-select-chips]");
    const leadingAction = declarations(".ui-multi-select > .ui-select__trigger > :is(.ui-select__action--leading, .ui-select__below--start) ~ .ui-multi-select__chips[data-ui-select-chips]");

    assert.match(medium, /margin-inline-start: min\(0px, calc\(0\.25rem - /);
    assert.match(small, /margin-inline-start: min\(0px, calc\(0\.125rem - /);
    assert.match(leadingAction, /margin-inline-start: 0;/);
});

test("MultiSelect Badges chips match standard Chips height, 6px input radius, and caption typography inside the trigger", () => {
    const badgeChip = declarations(".ui-badge-select .ui-multi-select__chips > .ui-multi-select__chip.ui-badge");
    const smallBadgeChip = declarations(".ui-badge-select.ui-input--small .ui-multi-select__chips > .ui-multi-select__chip.ui-badge");
    const largeBadgeChip = declarations(".ui-badge-select.ui-input--large .ui-multi-select__chips > .ui-multi-select__chip.ui-badge");
    const badgeTitle = declarations(".ui-badge-select .ui-multi-select__chips > .ui-multi-select__chip.ui-badge > .ui-badge__title");

    assert.match(badgeChip, /height: 1\.5rem;/);
    assert.match(badgeChip, /border-radius: var\(--ui-radius-input\);/);
    assert.match(badgeChip, /font-size: var\(--ui-text-caption-font-size\);/);
    assert.match(smallBadgeChip, /height: 1\.125rem;/);
    assert.match(largeBadgeChip, /height: 1\.75rem;/);
    assert.match(badgeTitle, /margin-block: 0;/);
    assert.match(badgeTitle, /text-box: normal;/);
});

test("Select and Menu empty placeholders match single-row 28px rhythm (24px on Small Select, 48px on mobile sheet)", () => {
    const selectEmpty = declarations(".ui-select__list > [data-ui-empty-placeholder]");
    const smallSelectEmpty = declarations(".ui-input--small .ui-select__popup:where(:not([data-ui-sheet])) [data-ui-empty-placeholder]");
    const smallSelectEmptyText = declarations(".ui-input--small .ui-select__popup:where(:not([data-ui-sheet])) [data-ui-empty-placeholder] > .ui-text");
    const menuEmpty = declarations(".ui-menu__host > [data-ui-empty-placeholder]");
    const sheetEmpty = declarations("[data-ui-sheet][popover] [data-ui-empty-placeholder]");

    assert.match(selectEmpty, /min-height: 1\.75rem;/);
    assert.match(selectEmpty, /padding: 0\.25rem 0\.5rem;/);
    assert.match(smallSelectEmpty, /min-height: 1\.5rem;/);
    assert.match(smallSelectEmptyText, /font-size: var\(--ui-text-caption-font-size\);/);
    assert.match(menuEmpty, /min-height: 1\.75rem;/);
    assert.match(menuEmpty, /padding: 0\.25rem 0\.5rem;/);
    assert.match(sheetEmpty, /min-height: 3rem;/);
});
