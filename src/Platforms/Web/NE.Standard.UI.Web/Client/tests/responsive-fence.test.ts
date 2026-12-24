// A responsive tier written inline wins at every width unless the stylesheet fences it into its band on elements carrying `[data-ui-r]`;
// this compiles the real stylesheet, verifies zero `[style*=...]` selectors remain, and checks that every fence and client style hook stays in sync.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, installFakeDom } from "./fake-dom.ts";

installFakeDom();

const { syncResponsiveStyleHook, syncStyleHook } = await import("../src/rendering/style-hooks.ts");

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** The `@media (max-width: …)` block that takes `variable` back below `breakpoint`, on `selector`. */
function fence(selector: string, variable: string, breakpoint: string): boolean {
    const pattern = new RegExp(`@media \\(max-width: ${breakpoint}\\) \\{[^}]*${selector.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")} \\{[^}]*${variable}: initial !important`);

    return pattern.test(css);
}

test("the compiled stylesheet contains zero [style*=...] substring selectors", () => {
    assert.equal(css.includes("[style*="), false, "all [style*=...] selectors were replaced with structural data-ui-* attributes");
});

test("every layout tier on a responsive component root is fenced into its band under :where([data-ui-r])", () => {
    for (const variable of ["--ui-width", "--ui-min-width", "--ui-max-width", "--ui-height", "--ui-min-height", "--ui-max-height", "--ui-margin", "--ui-padding", "--ui-border-thickness", "--ui-border-radius"]) {
        assert.ok(fence("[data-ui-id]:where([data-ui-r])", `${variable}-sm`, "639.98px"), `${variable}-sm is not fenced below sm`);
        assert.ok(fence("[data-ui-id]:where([data-ui-r])", `${variable}-md`, "767.98px"), `${variable}-md is not fenced below md`);
        assert.ok(fence("[data-ui-id]:where([data-ui-r])", `${variable}-xl`, "1279.98px"), `${variable}-xl is not fenced below xl`);
        assert.ok(fence("[data-ui-id]:where([data-ui-r])", `${variable}-xxl`, "1535.98px"), `${variable}-xxl is not fenced below xxl`);
    }
});

test("a border's tiers are fenced on the part that draws it under :where([data-ui-r])", () => {
    assert.ok(fence("[data-ui-has-border]:where([data-ui-r])", "--ui-border-thickness-sm", "639.98px"));
    assert.ok(fence("[data-ui-has-border]:where([data-ui-r])", "--ui-border-thickness-xxl", "1535.98px"));
    assert.ok(fence("[data-ui-has-radius]:where([data-ui-r])", "--ui-border-radius-sm", "639.98px"));
    assert.ok(fence("[data-ui-has-radius]:where([data-ui-r])", "--ui-border-radius-xxl", "1535.98px"));
});

test("a component's own spacing tiers and the splitter's tracks are fenced where they are reset under :where([data-ui-r])", () => {
    assert.ok(fence(".ui-stack-panel:where([data-ui-r])", "--ui-stack-panel-spacing-xl", "1279.98px"));
    assert.ok(fence(".ui-menu:where([data-ui-r])", "--ui-menu-spacing-xxl", "1535.98px"));
    assert.ok(fence(".ui-container:where([data-ui-r])", "--ui-split-columns-xl", "1279.98px"));
    assert.ok(fence(".ui-container:where([data-ui-r])", "--ui-split-rows-sm", "639.98px"));
});

test("aspect-ratio tiers are fenced on images and surfaces under :where([data-ui-r])", () => {
    assert.ok(fence(".ui-image:where([data-ui-r])", "--ui-aspect-ratio-xl", "1279.98px"));
    assert.ok(fence(".ui-surface:where([data-ui-r]),\n  .ui-card:where([data-ui-r])", "--ui-aspect-ratio-md", "767.98px"));
});

test("client style hooks mirror responsive tiers, pill radii, alignment tokens, fill heights and selection marks", () => {
    const element = FakeElement.of("ui-surface", { "data-ui-id": "1" });
    const set = (name: string, value: string): void => {
        (element.style.setProperty as (n: string, v: string) => void)(name, value);
        syncStyleHook(element as unknown as Element, name);
    };
    const clear = (name: string): void => {
        (element.style.removeProperty as (n: string) => void)(name);
        syncStyleHook(element as unknown as Element, name);
    };

    set("--ui-border-radius", "999px");
    set("--ui-border-radius-md", "8px");
    assert.equal(element.getAttribute("data-ui-r"), "");
    assert.equal(element.getAttribute("data-ui-has-radius"), "");
    assert.equal(element.getAttribute("data-ui-radius-shape"), "pill md-box");

    clear("--ui-border-radius");
    assert.equal(element.getAttribute("data-ui-radius-shape"), null);
    clear("--ui-border-radius-md");
    assert.equal(element.getAttribute("data-ui-has-radius"), null);
    assert.equal(element.getAttribute("data-ui-r"), null);

    set("--ui-align-h", "stretch");
    assert.equal(element.getAttribute("data-ui-align-h"), null);
    set("--ui-align-h", "center");
    assert.equal(element.getAttribute("data-ui-align-h"), "center");
    set("--ui-align-h", "start");
    set("--ui-align-h-md", "center");
    assert.equal(element.getAttribute("data-ui-align-h"), "md md-center");
    clear("--ui-align-h-md");
    assert.equal(element.getAttribute("data-ui-align-h"), null);

    set("--ui-align-v", "stretch");
    set("--ui-align-v-xl", "center");
    assert.equal(element.getAttribute("data-ui-align-v"), "stretch xl xl-center");
    assert.equal(element.getAttribute("data-ui-r"), "");

    set("--ui-height", "var(--ui-fill-height, 100%)");
    assert.equal(element.getAttribute("data-ui-has-height"), "");
    assert.equal(element.getAttribute("data-ui-height-fill"), "");

    set("--ui-selected-mark", "inset -2px 0 0 0 var(--ui-mark-selected)");
    assert.equal(element.getAttribute("data-ui-selected-mark"), "right");

    clear("--ui-align-v-xl");
    syncResponsiveStyleHook(element as unknown as Element);
    assert.equal(element.getAttribute("data-ui-r"), null);
});
