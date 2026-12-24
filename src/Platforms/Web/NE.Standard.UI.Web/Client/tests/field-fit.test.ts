// Rules read back from the compiled stylesheet: a select's floor never runs it past the cell it stands in, and a field's actions are
// one compact height whatever stands among them — a split button, padded by its parts alone, or a flyout's anchor.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** A selector list's entries, split at its own commas, not those inside a pseudo-class. */
function entries(list: string): string[] {
    const parts: string[] = [];
    let depth = 0;
    let start = 0;

    for (let i = 0; i < list.length; i++) {
        if (list[i] === "(")
            depth++;
        else if (list[i] === ")")
            depth--;
        else if (list[i] === "," && depth === 0) {
            parts.push(list.slice(start, i).trim());
            start = i + 1;
        }
    }

    parts.push(list.slice(start).trim());

    return parts;
}

/** The declarations of every rule whose selector list holds `selector` as one of its entries, joined. */
function declarationsOf(selector: string): string {
    const found: string[] = [];

    for (const rule of css.split("}")) {
        const open = rule.indexOf("{");

        if (open >= 0 && entries(rule.slice(0, open)).includes(selector))
            found.push(rule.slice(open + 1));
    }

    return found.join("\n");
}

test("a select's and a slider's floor yields to the room they stand in, as to an authored width", () => {
    for (const root of [".ui-select", ".ui-slider"])
        assert.match(declarationsOf(root), /min-width: [^;]*min\(min\(12rem, 100%\), var\(--ui-width-xxl/);
});

test("compound buttons and switchers among a field's or tab strip's actions keep no root padding and take compact inner padding", () => {
    const compound = ":not(.ui-split-button, .ui-multi-select--button, .ui-language-switcher)";

    for (const host of [".ui-text-input__action", ".ui-text-area__action", ".ui-select__action", ".ui-tabs__actions"]) {
        assert.match(declarationsOf(`${host} > .ui-button`), /min-height: [^;]*1\.5rem/);
        // Padded here too, a compound button stood 36px+ tall to the others' 28px and stretched a 32px field row to 38px.
        assert.doesNotMatch(declarationsOf(`${host} > .ui-button`), /padding/);
        assert.match(declarationsOf(`${host} > .ui-button${compound}`), /padding: [^;]*0\.25rem 0\.5rem\)/);
        assert.match(declarationsOf(`${host} > .ui-button${compound}:is([data-ui-text-icon]:not([data-ui-text-title], [data-ui-text-description]), .ui-theme-switcher)`), /padding: [^;]*0\.25rem\)/);
        assert.match(declarationsOf(`${host} > .ui-button > .ui-split-button__main`), /padding: [^;]*0\.25rem 0\.5rem\)/);
        assert.match(declarationsOf(`${host} > .ui-button > .ui-language-switcher__trigger`), /padding: [^;]*0\.25rem 0\.5rem\)/);
        assert.match(declarationsOf(`${host} > .ui-button[data-ui-text-icon]:not([data-ui-text-title], [data-ui-text-description]) > .ui-split-button__main`), /padding: [^;]*0\.25rem\)/);
    }

    for (const host of [".ui-text-input__action", ".ui-text-area__action", ".ui-select__action"]) {
        assert.match(declarationsOf(`.ui-input--small ${host} > .ui-button > .ui-split-button__main`), /padding: [^;]*0 0\.25rem\)/);
        assert.match(declarationsOf(`.ui-input--small ${host} > .ui-button > .ui-language-switcher__trigger`), /padding: [^;]*0 0\.25rem\)/);
    }

    // Standalone button-shaped controls must appear before compact action hosts so host rules win ties, and follow 24 / 32 / 40 px paddings.
    assert.ok(css.indexOf(".ui-split-button__main {") < css.indexOf(".ui-tabs__actions > .ui-button"));
    assert.ok(css.indexOf(".ui-theme-switcher {") < css.indexOf(".ui-tabs__actions > .ui-button"));
    assert.ok(css.indexOf(".ui-language-switcher__trigger {") < css.indexOf(".ui-tabs__actions > .ui-button"));
    assert.match(declarationsOf(":is(.ui-split-button, .ui-multi-select--button)[data-ui-text-icon]:not([data-ui-text-title], [data-ui-text-description]) > .ui-split-button__main"), /padding: [^;]*0\.375rem\)/);
    assert.match(declarationsOf(".ui-button--small:is(.ui-split-button, .ui-multi-select--button)[data-ui-text-icon]:not([data-ui-text-title], [data-ui-text-description]) > .ui-split-button__main"), /padding: [^;]*0\.125rem\)/);
    assert.match(declarationsOf(".ui-theme-switcher"), /padding: [^;]*0\.375rem\)/);
    assert.match(declarationsOf(".ui-theme-switcher.ui-button--small"), /padding: [^;]*0\.125rem\)/);
    assert.match(declarationsOf(".ui-language-switcher__trigger"), /padding: [^;]*0\.25rem 0\.75rem\)/);
    assert.match(declarationsOf(".ui-button--small.ui-language-switcher .ui-language-switcher__trigger"), /padding: [^;]*0\.125rem 0\.5rem\)/);
    assert.match(declarationsOf(".ui-button[hidden]"), /display:\s*none;/);
});

test("a small field's icon-only action fits its line: a small glyph and a hair of padding", () => {
    const compound = ":not(.ui-split-button, .ui-multi-select--button, .ui-language-switcher)";

    for (const host of [".ui-text-input__action", ".ui-text-area__action", ".ui-select__action"]) {
        const iconOnly = `.ui-input--small ${host} > .ui-button${compound}:is([data-ui-text-icon]:not([data-ui-text-title], [data-ui-text-description]), .ui-theme-switcher)`;

        // At the medium's 18 px glyph and 4 px round it stood 28 px tall and stretched the 24 px line.
        assert.match(declarationsOf(iconOnly), /padding: [^;]*0\.125rem\)/);
        // Read whole: the :not() list holds commas of its own, which the entry split above would cut.
        const glyph = `.ui-input--small ${host} > .ui-button[data-ui-text-icon]:not([data-ui-text-title], [data-ui-text-description]) .ui-text__icon:not(.ui-icon-size--small, .ui-icon-size--medium, .ui-icon-size--large)`;
        const themeGlyph = `.ui-input--small ${host} > .ui-button.ui-theme-switcher .ui-theme-switcher__icon:not(.ui-icon-size--small, .ui-icon-size--medium, .ui-icon-size--large)`;

        assert.match(css, new RegExp(`${glyph.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")}[\\s\\S]*?\\{\\s*font-size: 1rem;`));
        assert.match(css, new RegExp(`${themeGlyph.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")}[^{]*\\{\\s*font-size: 1rem;`));
    }
});

test("a flyout among a field's actions has its anchor compacted as the field's other buttons are", () => {
    const compound = ":not(.ui-split-button, .ui-multi-select--button, .ui-language-switcher)";

    for (const host of [".ui-text-input__action", ".ui-text-area__action", ".ui-select__action"]) {
        const anchor = `${host} > .ui-flyout > .ui-flyout__anchor > .ui-button`;

        assert.match(declarationsOf(anchor), /min-height: [^;]*1\.5rem/);
        assert.match(declarationsOf(`${anchor}${compound}`), /padding: [^;]*0\.25rem 0\.5rem\)/);
        assert.match(declarationsOf(`${anchor}.ui-button--ghost:not(.ui-disabled):not(.ui-loading):not(:disabled):where(:not([data-ui-popup-hover])):active`), /color: var\(--ui-color-on-surface\)/);
    }
});

test("caption-line header actions and expand triggers stay inside a 16 px box so they keep 2 px clearance above the field box below", () => {
    const compound = ":not(.ui-split-button, .ui-multi-select--button, .ui-language-switcher)";

    assert.match(declarationsOf(".ui-input__header-action > .ui-button"), /min-height: [^;]*1rem/);
    assert.match(declarationsOf(`.ui-input__header-action > .ui-button${compound}:is([data-ui-text-icon]:not([data-ui-text-title], [data-ui-text-description]), .ui-theme-switcher)`), /padding: [^;]*max\(0px, calc\(0\.0625rem - var\(--ui-border-width, 1px\)\)\)\)/);
    assert.match(declarationsOf(".ui-input__header-action > .ui-button[data-ui-text-icon]:not([data-ui-text-title], [data-ui-text-description]) > .ui-split-button__main"), /padding: [^;]*max\(0px, calc\(0\.0625rem - var\(--ui-border-width, 1px\)\)\)\)/);
    assert.doesNotMatch(declarationsOf(".ui-input__expand"), /padding:/);
    assert.match(declarationsOf(".ui-field-expand-dialog__close"), /padding:\s*0\.125rem;/);
});

test("an icon-only split button's root keeps no padding: an icon-only button's own would outrank the root's zero and pad its parts twice", () => {
    assert.match(declarationsOf(".ui-split-button.ui-button[data-ui-text-icon]:not([data-ui-text-title], [data-ui-text-description])"), /padding: [^;]*var\(--ui-padding, 0\)\)/);
});

test("a select's chevron stays the rightmost divided cell after any trailing action group", () => {
    const chevron = declarationsOf(".ui-select__trigger > .ui-select__chevron");

    assert.match(chevron, /order:\s*2;/);
    assert.match(chevron, /border-left:\s*1px solid var\(--ui-color-border\);/);
    assert.doesNotMatch(declarationsOf(".ui-select__action"), /border-left/);
    assert.equal(declarationsOf(".ui-select__trigger > .ui-select__action:not(.ui-select__action--leading)"), "");
});
