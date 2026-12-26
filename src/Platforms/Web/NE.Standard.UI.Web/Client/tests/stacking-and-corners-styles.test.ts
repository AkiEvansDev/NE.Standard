// The page's stacking order is one ladder of named steps in core/tokens.less, and a small part's corner inside a control follows
// the theme's shape through a token: read off the Less sources, since the compiled sheet has the numbers resolved. Children laid in
// one cell stand in their order, read off the compiled sheet.

import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { addOnEntries } from "./add-on-stylesheets.ts";

const styles = resolve(dirname(fileURLToPath(import.meta.url)), "../src/styles");
const addOnDirectories = [...new Set(addOnEntries.map(entry => dirname(entry)))];
const addOnSources = addOnDirectories.flatMap(folder => readdirSync(folder).filter(name => name.endsWith(".less")).map(name => ({ label: relative(resolve(styles, "../../../../../../"), join(folder, name)).replaceAll("\\", "/"), path: join(folder, name) })));
const sources = [
    ...["core", "components", "mixins"].flatMap(folder => readdirSync(join(styles, folder)).filter(name => name.endsWith(".less")).map(name => ({ label: `${folder}/${name}`, path: join(styles, folder, name) }))),
    ...addOnSources
];
const read = (source: string): string => readFileSync(join(styles, source), "utf8");

test("every layer above the page takes its step from the ladder, never a number of its own", () => {
    const numbered = sources
        .filter(source => source.label !== "core/tokens.less")
        .flatMap(source => [...readFileSync(source.path, "utf8").matchAll(/z-index: \d{2,}|\.ui-popup-surface\(\d+\)/g)].map(match => `${source.label}: ${match[0]}`));

    assert.deepEqual(numbered, []);
    assert.match(read("core/tokens.less"), /@ui-z-band: 30;[\s\S]*@ui-z-list: 40;[\s\S]*@ui-z-drawer: 50;[\s\S]*@ui-z-tooltip: 60;[\s\S]*@ui-z-dialog: 100;[\s\S]*@ui-z-notification: 200;/);
});

test("a small part's corner — a grip, a stepper, a time segment, a tree's chevron, a field's own picture — scales with the theme", () => {
    for (const source of ["mixins/row-grip.less", "mixins/field.less", "components/ui-temporal-input.less", "components/ui-tree.less", "components/ui-image-input.less"])
        // A pill's 999px and a circle's 50% are shapes, not corners.
        assert.doesNotMatch(read(source), /border-radius: (?!999px)(?:[1-9][\d.]*px|0\.\d+rem)/, source);
});

test("children laid in one cell stand in their order: each is positioned, weightless and with no layer of its own", async () => {
    const source = resolve(styles, "../ui.less");
    const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;
    const rule = /:where\(\.ui-container, \.ui-surface,[^)]*\) > :where\(\[data-ui-id\]\),\s*:where\(\.ui-container, \.ui-surface,[^)]*\) > :where\(\.ui-pane-container__place\) \{([^}]*)\}/.exec(css);

    assert.ok(rule !== null, "no rule positions a placed child");
    assert.match(rule[1], /position: relative;/);
    // A z-index would make each child a stacking context, holding a popup inside under its later siblings.
    assert.doesNotMatch(rule[1], /z-index/);
});

test("rounded corners follow @ui-corner-shape, nested 2px channels step to @ui-nested-corner-shape, and circles and pills stay round", async () => {
    assert.match(read("core/tokens.less"), /@ui-corner-shape: squircle;[\s\S]*@ui-nested-corner-shape: ~"superellipse\(1\.5\)";/);

    const directCornerShape = sources
        .filter(source => source.label !== "core/tokens.less")
        .flatMap(source => [...readFileSync(source.path, "utf8").matchAll(/corner-shape:\s*(?:squircle|~"superellipse|superellipse)/g)].map(match => `${source.label}: ${match[0]}`));

    assert.deepEqual(directCornerShape, []);

    const entry = resolve(styles, "../ui.less");
    const css = (await less.render(readFileSync(entry, "utf8"), { filename: entry })).css;
    const ruleBody = (selector: string): string => {
        const start = css.indexOf(`\n${selector} {`);

        assert.ok(start >= 0, `missing rule for ${selector}`);
        return css.slice(css.indexOf("{", start) + 1, css.indexOf("}", start));
    };

    const groupBody = ruleBody(".ui-button-group");
    assert.match(groupBody, /var\(--ui-border-radius, var\(--ui-radius-button\)\)/);
    assert.match(groupBody, /corner-shape: var\(--ui-corner-shape, squircle\);/);

    const groupItemBody = ruleBody(".ui-button-group__item > .ui-button");
    assert.match(groupItemBody, /calc\(var\(--ui-radius-button\) - 2px\)/);
    assert.match(groupItemBody, /corner-shape: superellipse\(1\.5\);/);
    assert.match(ruleBody(".ui-button-group--small .ui-button-group__item > .ui-button > .ui-button__content.ui-text-type--body"), /line-height: var\(--ui-text-caption-line-height\);/);
    assert.match(ruleBody(".ui-button-group--small .ui-button-group__item > .ui-button"), /0\.125rem 0\.5rem/);

    assert.match(ruleBody(".ui-color-input__tabs"), /border-radius: var\(--ui-radius-button\);\s*corner-shape: squircle;/);
    assert.match(ruleBody(".ui-color-input__tab"), /border-radius: calc\(var\(--ui-radius-button\) - 2px\);\s*corner-shape: superellipse\(1\.5\);/);
    assert.match(ruleBody(".ui-color-input__swatch"), /corner-shape: superellipse\(1\.5\);/);

    assert.match(ruleBody('[data-ui-radius-shape~="pill"]'), /--ui-corner-shape: round;/);

    for (const circleSelector of [
        ".ui-button--circle",
        ".ui-surface--circle",
        ".ui-image--circle",
        ".ui-image-input--avatar > .ui-image-input__surface",
        ".ui-icon--image.ui-icon--circle::before",
        ".ui-icon--circle[data-ui-icon-failed]::before",
        ".ui-text--icon-content > .ui-text__icon:is(.ui-icon--image, [data-ui-icon-failed]).ui-icon--circle",
        [".ui-surface", ".ui-card", ".ui-expander"].map(surface => `${surface}[data-ui-surface-image][data-ui-surface-image-blur]`).join(",\n")
    ])
        assert.match(ruleBody(circleSelector), /corner-shape: round;/, circleSelector);

    for (const shapeSelector of [".ui-switch__box", ".ui-slider__track", ".ui-radio-group__dot"])
        assert.doesNotMatch(ruleBody(shapeSelector), /corner-shape:\s*(?:squircle|superellipse)/, shapeSelector);
});
