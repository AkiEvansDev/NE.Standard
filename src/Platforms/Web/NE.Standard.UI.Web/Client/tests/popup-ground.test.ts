// Every popup matches its host container's ground tier (`--ui-color-background` on the page, the host's `Surface` fill inside lifted
// surfaces/dialogs/drawers, or `--ui-field-rest` inside `Filled` `CodeInput`), framed by `@ui-popup-edge` at `.ui-elevation-3()`,
// without stepping cascading submenus further.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

let computedStyles: Readonly<Record<string, string>> = {};

installFakeDom({
    getComputedStyle: () => ({
        getPropertyValue: (name: string) => computedStyles[name] ?? ""
    })
});

const { carryPopupGround } = await import("../src/interactions/anchored-popup.ts");

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** The declarations of the first rule whose selector list is exactly `selector`, or null. */
function declarations(selector: string): string | null {
    const start = css.indexOf(`\n${selector} {`);

    return start < 0 ? null : css.slice(start + selector.length + 3, css.indexOf("}", start));
}

const Ground = "var(--ui-popup-ground, var(--ui-popup-base, var(--ui-color-background)))";
const Edge = "var(--ui-popup-border, var(--ui-page-mark))";

test("every popup paints its tier's popup ground with its tier's edge, elevation 3, and tier-matched inner tokens", () => {
    for (const popup of [".ui-select__popup", ".ui-tooltip", ".ui-flyout__content", ".ui-context-menu", ".ui-slider__bubble", ".ui-action-bar:not(.ui-action-bar--strip)"]) {
        const rule = declarations(popup) ?? "";

        assert.ok(rule.includes(`background: ${Ground};`), `${popup} does not paint the popup ground`);
        assert.ok(rule.includes(`border: var(--ui-border-width, 1px) solid ${Edge};`), `${popup} does not wear the popup edge`);
        assert.ok(rule.includes("box-shadow: 0 8px 24px var(--ui-color-shadow), 0 2px 6px var(--ui-color-shadow);"), `${popup} does not sit at elevation 3`);
        assert.ok(rule.includes(`--ui-surface-fill: ${Ground};`), `a field in ${popup} mixes into another ground`);
        assert.ok(rule.includes(`--ui-ground: ${Ground};`), `a part cut out of ${popup} paints another ground`);
        assert.ok(rule.includes("--ui-field-ground-share: initial;"), `a field in ${popup} inherits an enclosing surface's share`);
        assert.ok(rule.includes("--ui-surface-step: var(--ui-popup-surface-step, initial);"), `a nested surface in ${popup} ignores the popup tier's step`);
        assert.ok(rule.includes("--ui-color-border: var(--ui-popup-divider, var(--ui-page-border));"), `a divider in ${popup} ignores the popup tier's divider`);
        assert.ok(rule.includes("--ui-color-mark: var(--ui-popup-border, var(--ui-page-mark));"), `a control mark in ${popup} ignores the popup tier's mark`);
    }

    const tail = declarations(".ui-slider__bubble::after") ?? "";

    assert.ok(tail.includes(`background: ${Ground};`), "a slider bubble's tail does not paint the popup ground");
    assert.ok(tail.includes(`border-right: var(--ui-border-width, 1px) solid ${Edge};`), "a slider bubble's tail border does not match the popup edge");
    assert.doesNotMatch(css, /::after \{[^}]*background: var\(--ui-color-surface\)/, "a popup's tail is still the page's surface colour");
    assert.ok(declarations(".ui-drag-picture")?.includes("background: var(--ui-color-surface);"), "a borderless drag picture does not stay on the surface ground");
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

test("surface panels and dialogs publish their own ground as the popup tier without stepping child popups or single-row Filled fields", () => {
    // Not its own fill: a colour of the panel's own would be the ground of entries written in the page's ink.
    assert.ok(declarations(".ui-surface--surface")?.includes("--ui-surface-fill: var(--ui-surface-color, var(--ui-surface-step, var(--ui-color-surface)));"), "a nested surface panel does not step off an enclosing surface ground");
    assert.match(declarations(".ui-surface--surface") ?? "", /border-color: var\(--ui-border-color-xxl,[\s\S]*var\(--ui-surface-step-edge, var\(--ui-color-border\)\)\)+;/, "a nested surface panel does not step its 1px contour off its lifted fill");
    assert.ok(declarations(".ui-surface--surface")?.includes("--ui-popup-ground: var(--ui-surface-step, var(--ui-color-surface));"), "a surface panel does not publish its ground to popups opened inside it");
    assert.ok(declarations(".ui-surface--surface")?.includes("--ui-popup-border: color-mix(in srgb, var(--ui-surface-step, var(--ui-color-surface)) 86%, var(--ui-color-on-surface) 14%);"), "a surface panel does not step popup borders off its ground");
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
    assert.ok(declarations(".ui-dialog__surface")?.includes("--ui-popup-ground: var(--ui-color-surface);"), "the dialog does not publish its surface ground to popups inside it");
    assert.ok(declarations(".ui-dialog__surface")?.includes("--ui-surface-step: color-mix(in srgb, var(--ui-color-surface) 92%, var(--ui-color-on-surface) 8%);"), "the dialog leaves nested surface panels unstepped");
    assert.ok(declarations(".ui-dialog__surface")?.includes("--ui-surface-step-edge: color-mix(in srgb, color-mix(in srgb, var(--ui-color-surface) 92%, var(--ui-color-on-surface) 8%) 92%, var(--ui-color-on-surface) 8%);"), "the dialog leaves nested surface borders unstepped");
    assert.equal(declarations(flyoutChild), null, "a flyout steps child popups above its own ground");
    assert.ok(declarations(".ui-field-box")?.includes("--ui-color-border: var(--ui-field-border, var(--ui-page-border));"), "a Filled field box does not step its borders and dividers off --ui-field-rest on lifted grounds");
    assert.ok(declarations(fieldChild)?.includes("--ui-surface-fill: var(--ui-field-rest);"), "a Filled field box does not lift nested controls off --ui-field-rest");
    assert.doesNotMatch(declarations(fieldChild) ?? "", /--ui-popup-ground/, "a single-row Filled field box lifts dropdown popups off the enclosing container's ground");
    assert.ok(declarations(".ui-notification")?.includes("--ui-surface-fill: var(--ui-color-surface);"), "a notification gives a surface button its own surface base");
    assert.ok(declarations(".ui-button--surface")?.includes("background-color: var(--ui-surface-color, color-mix(in srgb, var(--ui-color-on-surface) var(--ui-button-surface-share, 12%), var(--ui-surface-fill, var(--ui-color-background))));"), "a surface button does not step off its enclosing surface fill");

    for (const ground of [".ui-surface--background", ".ui-surface--tinted", ".ui-dialog__surface[data-ui-dialog-surface=\"background\"]", ".ui-dialog__surface[data-ui-dialog-surface=\"tinted\"]", ".ui-dialog[data-ui-dialog-placement=\"bottom\"] > .ui-dialog__surface:not([data-ui-dialog-surface])", "[data-ui-sheet][popover]"])
        assert.ok(declarations(ground)?.includes("--ui-popup-ground: initial;") && declarations(ground)?.includes("--ui-popup-border: initial;") && declarations(ground)?.includes("--ui-field-ground-share: initial;") && declarations(ground)?.includes("--ui-surface-step: initial;") && declarations(ground)?.includes("--ui-surface-step-edge: initial;") && declarations(ground)?.includes("--ui-field-border: initial;") && declarations(ground)?.includes("--ui-color-border: var(--ui-page-border);"), `${ground} keeps a surface ancestor's step`);
});

test("carryPopupGround forwards the anchor's popup tier onto a body popup under the same theme and clears it across themes", () => {
    const theme = FakeElement.of("div", { "data-ui-theme": "dark" });
    const anchor = FakeElement.of("button");
    const popup = FakeElement.of("div");

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(theme.append(anchor, popup));

    computedStyles = {
        "--ui-popup-ground": "#242424",
        "--ui-popup-border": "#3d3d3d",
        "--ui-popup-divider": "#323232"
    };
    carryPopupGround(real(anchor), real(popup));

    assert.equal(popup.style["--ui-popup-ground"], "#242424");
    assert.equal(popup.style["--ui-popup-border"], "#3d3d3d");
    assert.equal(popup.style["--ui-popup-divider"], "#323232");

    const bodyPopup = FakeElement.of("div");

    fakeDocument.body.append(bodyPopup);
    carryPopupGround(real(anchor), real(bodyPopup));

    assert.equal("--ui-popup-ground" in bodyPopup.style, false);
    assert.equal("--ui-popup-border" in bodyPopup.style, false);
    assert.equal("--ui-popup-divider" in bodyPopup.style, false);
});
