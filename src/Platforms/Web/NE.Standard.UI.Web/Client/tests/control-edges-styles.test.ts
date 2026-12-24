// Read back from the compiled stylesheet: what says a control is there is drawn in the palette's mark, which reads 3:1 on its ground
// (WCAG 1.4.11) — Outline's and Underline's edges, an unchecked box's, radio's and switch's ring and a switch's knob — Filled is the
// elevated ground alone at rest, rounded all round and answering pointer hover with the mark edge, and a reader who asks the system for more contrast gets every
// border in the mark.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;
const fieldList = [".ui-text-input__row", ".ui-number-input__row", ".ui-temporal-input__row", ".ui-file-input__row", ".ui-color-input__row", ".ui-select__trigger"];
const boxList = [...fieldList, ".ui-field-box"];
const stateList = [...boxList, ".ui-image-input__surface"];

function onBoxes(prefix: string, suffix = "", indent = ""): string {
    return boxList.map(part => `${indent}${prefix} > ${part}${suffix}`).join(",\n");
}

function onStates(prefix: string, suffix = "", indent = ""): string {
    return stateList.map(part => `${indent}${prefix} > ${part}${suffix}`).join(",\n");
}

/** The declarations of the first rule whose selector is exactly `selector`, or null. */
function declarations(selector: string): string | null {
    const start = css.indexOf(`\n${selector} {`);

    return start < 0 ? null : css.slice(css.indexOf("{", start) + 1, css.indexOf("}", start));
}

test("a Filled field is the elevated ground alone at rest, rounded all round, and reveals a soft mark contour under the pointer", () => {
    assert.equal(declarations(onBoxes(".ui-input--filled")), null);
    assert.equal(declarations(".ui-input--filled.ui-image-input--inline > .ui-image-input__surface"), null);
    assert.doesNotMatch(css, /\.ui-input--tonal/);
    assert.match(css, /:where\(\.ui-input--filled:not\(\.ui-select--quiet\)[^{]*:hover \{\s*border-color: var\(--ui-color-mark\);/);
});

test("an Outline field's border and an Underline field's rule are the mark, not a divider's border", () => {
    assert.match(declarations(onBoxes(".ui-input--outline")) ?? "", /border-color: var\(--ui-color-mark\);/);
    assert.match(declarations(onBoxes(".ui-input--underline")) ?? "", /border-color: var\(--ui-color-mark\);/);
    assert.match(declarations(".ui-input--outline.ui-image-input--inline > .ui-image-input__surface") ?? "", /border-color: var\(--ui-color-mark\);/);
});

test("an unchecked checkbox's, radio's and switch's ring and a switch's knob are the mark", () => {
    for (const box of [".ui-checkbox__box", ".ui-radio-group__dot", ".ui-switch__box"])
        assert.match(declarations(box) ?? "", /border-style: solid;\s*border-color: var\(--ui-color-mark\);\s*border-width: var\(--ui-border-thickness-xxl, [^;]*var\(--ui-border-width, 1px\)/, `${box} rings in another colour`);

    assert.match(declarations(".ui-switch__box::after") ?? "", /background: var\(--ui-color-mark\);/);
});

test("more contrast asked of the system lifts every border to the mark on each palette's element", () => {
    const block = /@media \(prefers-contrast: more\) \{\s*\[data-ui-theme\] \{([^}]*)\}/.exec(css)?.[1] ?? "";

    assert.match(block, /--ui-color-border: var\(--ui-color-mark\);/);
});

test("a search's field in its list is drawn by the same rules, under a head wearing its appearance; Ghost's line is a divider", () => {
    assert.match(css, /\.ui-search__head\.ui-input--ghost > \.ui-search__field \{[^}]*border-color: var\(--ui-color-border\);/);
    assert.doesNotMatch(css, /ui-search__field--/);
});

test("a Ghost field shows its focus's wash under the pointer and no edge, steps up its text when hovered while focused, and drops its wash under a row's own wash", () => {
    const wash = /background: var\(--ui-wash-hover\);/;
    const hover = /\n {2}:where\(\.ui-input--ghost[^{]*:hover \{([^}]*)\}/.exec(css)?.[1] ?? "";
    const boxHover = /\n {2}:where\(\.ui-text-area\.ui-input--ghost[^{]*\) > \.ui-field-box:hover \{([^}]*)\}/.exec(css)?.[1] ?? "";

    assert.match(hover, wash);
    assert.match(boxHover, wash);
    assert.doesNotMatch(hover, /border-color/);
    assert.ok(!css.includes(":where(.ui-input--ghost:not(.ui-disabled):not(.ui-readonly)) > .ui-field-box:hover"), "every ghost box answers the pointer");
    assert.match(css, /:where\(\.ui-input--ghost[^{]*:hover \.ui-field,[\s\S]*?:hover \.ui-theme-switcher__label \{\s*color: var\(--ui-text-selected\);/);

    const pictureRow = /\.ui-input--ghost\.ui-image-input:not\(\.ui-image-input--multiple\)[^{]*:hover \{([^}]*)\}/.exec(css)?.[1] ?? "";

    assert.match(pictureRow, wash);
    assert.doesNotMatch(css, /\.ui-key-value-action__value-input \.ui-input--ghost:not\([^{]*\):hover \{/);

    const underRow = /\.ui-key-value-action__row[^{]*:hover \.ui-input--ghost:not\(\.ui-disabled\) > \.ui-text-input__row,[\s\S]*?\{([^}]*)\}/.exec(css)?.[1] ?? "";

    assert.match(underRow, /background: none;/);
});

test("a range's track reads in the mark, a picture's drop edge rests in the border and steps up to the mark on hover, while a button group sits borderless on a field's recessed ground", () => {
    assert.match(declarations(".ui-slider__input::-webkit-slider-runnable-track") ?? "", /background-color: var\(--ui-color-mark\);/);
    assert.match(declarations(".ui-image-input__surface") ?? "", /border-color: var\(--ui-color-border\);/);
    assert.match(css, /\.ui-image-input:not\([^{]*:hover \{\s*border-color: var\(--ui-color-mark\);/);
    const buttonGroup = declarations(".ui-button-group") ?? "";
    assert.match(buttonGroup, /background-color: var\(--ui-surface-color, var\(--ui-field-rest\)\);/);
    assert.match(buttonGroup, /var\(--ui-border-thickness, 0\)/);
});

test("a warning and an info colour a field's edge in their own colour as an error does, in every appearance and through a focus", () => {
    const marked = ":is(.ui-invalid, .ui-validation--warning, .ui-validation--info)";
    const focus = ":focus-within:where(:not([data-ui-pointer-focus], [data-ui-focus-within='pointer']))";
    const color = /var\(--ui-validation-color, var\(--ui-color-danger-ink\)\)/;

    assert.match(declarations(onStates(marked)) ?? "", color);
    assert.match(declarations(onStates(`${marked}:not(.ui-disabled):where(:not(.ui-input--no-focus-edge))`, focus)) ?? "", /border-color: var\(--ui-validation-color, var\(--ui-color-danger-ink\)\);/);
    assert.ok(css.includes(onStates(`.ui-input--ghost${marked}:not(.ui-disabled)`, ":focus-within")), "a ghost's edge drops a message under focus");
    assert.ok(css.includes(":not(.ui-invalid, .ui-validation--warning, .ui-validation--info) > .ui-image-input__surface"), "a picture's hover covers a message's edge");
});

test("a field told to leave out its focus edge draws no brand edge under a focus, and the forced palette still marks it", () => {
    const focus = ":focus-within:where(:not([data-ui-pointer-focus], [data-ui-focus-within='pointer']))";
    const rules = [...css.matchAll(/([^{}]+)\{([^}]*)\}/g)].map(match => ({ selector: match[1].trim(), body: match[2] }));
    const edges = rules.filter(rule => rule.selector.includes(focus) && rule.body.includes("var(--ui-mark-field)") && !rule.selector.startsWith(".ui-color-input__field-input"));

    assert.ok(edges.length >= 2, "the field's focus edges were not found");

    for (const rule of edges)
        assert.ok(rule.selector.split(",\n").filter(part => part.includes(focus)).every(part => part.includes(":where(:not(.ui-input--no-focus-edge))")), `a focus edge drawn without the guard: ${rule.selector}`);

    assert.match(declarations(onStates(":not(.ui-disabled):where(:not(.ui-input--no-focus-edge))", focus)) ?? "", /border-color: var\(--ui-mark-field\);/, "the shared focus border is missing");
    assert.match(declarations(onStates(":not(.ui-disabled)", focus, "  ")) ?? "", /outline: 2px solid Highlight;/, "the forced palette drops the field's focus");
});

test("disabled Filled controls compensate their ground share under 0.4 root opacity and sideways tables keep max-content header tracks", () => {
    assert.match(declarations(".ui-input--filled.ui-disabled") ?? "", /--ui-field-ground-share: 14%;/);
    assert.match(declarations(".ui-button-group.ui-disabled") ?? "", /--ui-field-ground-share: 14%;/);
    assert.match(declarations(".ui-button--surface:is(.ui-disabled, :disabled)") ?? "", /--ui-button-surface-share: 20%;/);
    assert.match(declarations(".ui-table:is(.ui-scroll-x--auto, .ui-scroll-x--always) > .ui-table__scroll") ?? "", /grid-auto-rows: max-content;/);
    assert.doesNotMatch(css, /\.ui-table\[data-ui-table-scrollbar\] > \.ui-table__scroll > :not\(\.ui-table__host\)/);
});
