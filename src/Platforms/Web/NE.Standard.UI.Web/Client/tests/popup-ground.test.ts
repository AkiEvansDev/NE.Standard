// A popup is one step above the ground it opens from: the page's surface colour over the page, a step over a surface panel's fill
// inside one (a surface panel, the dialog), and the page's again inside a Background or Tinted ground; a popup living on the body
// is given its anchor's step, unless the anchor stands under another theme than the body's.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** The declarations of the first rule whose selector list is exactly `selector`, or null. */
function declarations(selector: string): string | null {
    const start = css.indexOf(`\n${selector} {`);

    return start < 0 ? null : css.slice(start + selector.length + 3, css.indexOf("}", start));
}

const Ground = "var(--ui-popup-ground, var(--ui-popup-base, var(--ui-color-surface)))";
const Step = (fill: string): string => `--ui-popup-ground: color-mix(in srgb, ${fill} 92%, var(--ui-color-on-surface) 8%);`;

test("every popup paints the popup ground, and a field or a part inside it stands on that ground", () => {
    for (const popup of [".ui-select__popup", ".ui-tooltip", ".ui-flyout__content", ".ui-context-menu"]) {
        const rule = declarations(popup) ?? "";

        assert.ok(rule.includes(`background: ${Ground};`), `${popup} does not paint the popup ground`);
        assert.ok(rule.includes(`--ui-surface-fill: ${Ground};`), `a field in ${popup} mixes into another ground`);
        assert.ok(rule.includes(`--ui-ground: ${Ground};`), `a part cut out of ${popup} paints another ground`);
        assert.ok(rule.includes(`--ui-color-border: color-mix(in srgb, ${Ground} 92%, var(--ui-color-on-surface) 8%);`), `a divider in ${popup} does not step off the popup ground`);
    }

    assert.doesNotMatch(css, /::after \{[^}]*background: var\(--ui-color-surface\)/, "a popup's tail is still the page's surface colour");
});

test("a field in a dialog mixes its ground from the dialog's own fill, whatever the dialog's surface", () => {
    const grounds: Readonly<Record<string, string>> = {
        ".ui-dialog__surface": "var(--ui-color-surface)",
        ".ui-dialog__surface[data-ui-dialog-surface=\"background\"]": "var(--ui-color-background)",
        ".ui-dialog__surface[data-ui-dialog-surface=\"tinted\"]": "color-mix(in srgb, var(--ui-color-primary) var(--ui-tint-share, 20%), var(--ui-tint-ground, var(--ui-color-background)))"
    };

    for (const [surface, fill] of Object.entries(grounds))
        assert.ok(declarations(surface)?.includes(`--ui-surface-fill: ${fill};`), `a field in ${surface} mixes into the page it covers`);

    // The tinted mix is written once and painted from there, so the ground a field mixes into is the one the dialog shows.
    assert.ok(declarations(".ui-dialog__surface[data-ui-dialog-surface=\"tinted\"]")?.includes("background: var(--ui-surface-fill);"), "the tinted dialog paints another mix than its fill");
});

test("a surface panel lifts the popups and nested Surface panels opened from it one step above the surface ground, and the page's grounds take the step back", () => {
    // Not its own fill: a colour of the panel's own would be the ground of entries written in the page's ink.
    assert.ok(declarations(".ui-surface--surface")?.includes("--ui-surface-fill: var(--ui-surface-color, var(--ui-surface-step, var(--ui-color-surface)));"), "a nested surface panel does not step off an enclosing surface ground");
    assert.match(declarations(".ui-surface--surface") ?? "", /border-color: var\(--ui-border-color-xxl,[\s\S]*var\(--ui-surface-step-edge, var\(--ui-color-border\)\)\)+;/, "a nested surface panel does not step its 1px contour off its lifted fill");
    assert.ok(declarations(".ui-surface--surface")?.includes(Step("var(--ui-surface-step, var(--ui-color-surface))")), "a surface panel leaves its popups at the page's level");
    assert.ok(declarations(".ui-surface--surface")?.includes("--ui-field-ground-share: 8%;"), "a surface panel sets its fields' lift share");
    assert.equal(/--ui-color-border\s*:/.test(declarations(".ui-surface--surface") ?? ""), false, "a surface panel keeps its outer edge on the page border at rest");
    const surfaceChild = ":where(.ui-surface--surface) > :where(:not(.ui-surface--surface, .ui-surface--background, .ui-surface--tinted))";
    const dialogChild = ":where(.ui-dialog__surface) > :where(:not(.ui-surface--surface, .ui-surface--background, .ui-surface--tinted))";
    const flyoutChild = ":where(.ui-flyout__content) > :where(:not(.ui-surface--surface, .ui-surface--background, .ui-surface--tinted))";
    const fieldChild = ":where(.ui-field-box) > :where(:not(.ui-field-box, .ui-button-group, .ui-color-input__tabs))";

    assert.ok(declarations(surfaceChild)?.includes("--ui-surface-step: color-mix(in srgb, var(--ui-surface-fill) 92%, var(--ui-color-on-surface) 8%);"), "an outer surface panel does not lift nested surface panels to arbitrary depth");
    assert.ok(declarations(surfaceChild)?.includes("--ui-surface-step-edge: color-mix(in srgb, color-mix(in srgb, var(--ui-surface-fill) 92%, var(--ui-color-on-surface) 8%) 92%, var(--ui-color-on-surface) 8%);"), "an outer surface panel does not lift nested surface borders");
    assert.ok(declarations(surfaceChild)?.includes("--ui-color-border"), "surface children step their inner borders up");
    assert.ok(declarations(surfaceChild)?.includes("--ui-field-border: color-mix(in srgb, var(--ui-surface-fill, var(--ui-color-surface)) 84%, var(--ui-color-on-surface) 16%);"), "surface children do not lift Filled field borders above --ui-field-rest");
    assert.ok(declarations(dialogChild)?.includes("--ui-field-border: color-mix(in srgb, var(--ui-surface-fill, var(--ui-color-surface)) 84%, var(--ui-color-on-surface) 16%);"), "dialog children do not lift Filled field borders above --ui-field-rest");
    assert.ok(declarations(".ui-dialog__surface")?.includes(Step("var(--ui-color-surface)")), "the dialog leaves its popups at the page's level");
    assert.ok(declarations(".ui-dialog__surface")?.includes("--ui-surface-step: color-mix(in srgb, var(--ui-color-surface) 92%, var(--ui-color-on-surface) 8%);"), "the dialog leaves nested surface panels unstepped");
    assert.ok(declarations(".ui-dialog__surface")?.includes("--ui-surface-step-edge: color-mix(in srgb, color-mix(in srgb, var(--ui-color-surface) 92%, var(--ui-color-on-surface) 8%) 92%, var(--ui-color-on-surface) 8%);"), "the dialog leaves nested surface borders unstepped");
    assert.ok(declarations(".ui-flyout__content")?.includes("--ui-surface-step: color-mix(in srgb, var(--ui-popup-ground, var(--ui-popup-base, var(--ui-color-surface))) 94%, var(--ui-color-on-surface) 6%);"), "a flyout leaves nested surface panels unstepped");
    assert.ok(declarations(flyoutChild)?.includes("--ui-popup-ground: var(--ui-surface-step);"), "a flyout leaves child popups on its own ground");
    assert.ok(declarations(".ui-field-box")?.includes("--ui-color-border: var(--ui-field-border, var(--ui-page-border));"), "a Filled field box does not step its borders and dividers off --ui-field-rest on lifted grounds");
    assert.ok(declarations(fieldChild)?.includes("--ui-surface-fill: var(--ui-field-rest);"), "a Filled field box does not lift nested controls off --ui-field-rest");
    assert.ok(declarations(".ui-notification")?.includes("--ui-surface-fill: var(--ui-color-surface);"), "a notification gives a surface button its own surface base");
    assert.ok(declarations(".ui-button--surface")?.includes("background-color: var(--ui-surface-color, color-mix(in srgb, var(--ui-color-on-surface) var(--ui-button-surface-share, 12%), var(--ui-surface-fill, var(--ui-color-background))));"), "a surface button does not step off its enclosing surface fill");

    for (const ground of [".ui-surface--background", ".ui-surface--tinted", ".ui-dialog__surface[data-ui-dialog-surface=\"background\"]", ".ui-dialog__surface[data-ui-dialog-surface=\"tinted\"]", ".ui-dialog[data-ui-dialog-placement=\"bottom\"] > .ui-dialog__surface:not([data-ui-dialog-surface])", "[data-ui-sheet][popover]"])
        assert.ok(declarations(ground)?.includes("--ui-popup-ground: initial;") && declarations(ground)?.includes("--ui-field-ground-share: initial;") && declarations(ground)?.includes("--ui-surface-step: initial;") && declarations(ground)?.includes("--ui-surface-step-edge: initial;") && declarations(ground)?.includes("--ui-field-border: initial;") && declarations(ground)?.includes("--ui-color-border: var(--ui-page-border);"), `${ground} keeps a surface ancestor's step`);
});

let computedGround = "";

installFakeDom({ getComputedStyle: () => ({ getPropertyValue: (name: string) => (name === "--ui-popup-ground" ? ` ${computedGround}` : "") }) });

const { carryPopupGround } = await import("../src/interactions/anchored-popup.ts");

test("a popup on the body takes its anchor's ground, and gives it back once opened from the page", () => {
    const anchor = FakeElement.of("ui-tabs");
    const popup = FakeElement.of("ui-tab-overflow__menu");

    fakeDocument.body.append(anchor, popup);

    computedGround = "color-mix(in srgb, #262626 92%, #cccccc 8%)";
    carryPopupGround(real(anchor), real(popup));

    assert.equal(popup.style["--ui-popup-ground"], computedGround);

    computedGround = "";
    carryPopupGround(real(anchor), real(popup));

    assert.equal("--ui-popup-ground" in popup.style, false);
});

test("a popup on the body keeps the page's ground for an anchor under another theme, whose colours its words are not in", () => {
    const anchor = FakeElement.of("ui-tabs");
    const popup = FakeElement.of("ui-tooltip");

    fakeDocument.body.append(FakeElement.of("", { "data-ui-theme": "dark" }).append(anchor), popup);

    computedGround = "color-mix(in srgb, #262626 92%, #cccccc 8%)";
    carryPopupGround(real(anchor), real(popup));

    assert.equal("--ui-popup-ground" in popup.style, false);
});
