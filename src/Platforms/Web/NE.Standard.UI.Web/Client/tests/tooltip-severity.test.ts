// A validation mark's words wear its severity, and an anchor naming `--ui-tooltip-accent` or `data-ui-tooltip-accent` wears its own
// colour down the tooltip's leading inset capsule bar, with all four rounded corners intact, no arrow beak, and unpainted inner marks
// positioned against their enclosing `[data-ui-tooltip-mark]` box at a clean 6 px gap.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, clearTimeout, innerWidth: 1024, innerHeight: 768 },
    getComputedStyle: (element: unknown) => ({
        getPropertyValue: (name: string) => {
            const inline = (element as HTMLElement).style?.getPropertyValue?.(name)?.trim() ?? "";

            return inline.length > 0 ? inline : name === "--ui-tooltip-accent" ? "rgba(0, 0, 0, 0)" : "";
        },
        transform: "none",
        filter: "none",
        perspective: "none",
        position: "static",
        overflowX: "visible",
        overflowY: "visible"
    }),
    ResizeObserver: class {
        public observe(): void {
        }

        public unobserve(): void {
        }
    }
});

const { pinTooltip, startTooltips, tooltips } = await import("../src/interactions/tooltip-engine.ts");
const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/styles/components/ui-tooltip.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

startTooltips();

function anchor(attributes: Record<string, string>, className = "ui-validation-mark"): FakeElement {
    const element = FakeElement.of(className, attributes, "span");

    element.rect = { left: 100, top: 100, width: 8, height: 8 };
    fakeDocument.body.append(element);

    return element;
}

function resetBody(): void {
    const kept = fakeDocument.body.children.filter(child => child.id === "ui-tooltip");

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(...kept);
}

function tooltip(): FakeElement {
    const element = fakeDocument.body.querySelector(".ui-tooltip");

    assert.ok(element !== null);

    return element;
}

test("a mark's tooltip wears its severity or custom accent, and the next tooltip with neither drops both", () => {
    resetBody();

    pinTooltip(real(anchor({ "data-ui-tooltip": "Name a person", "data-ui-tooltip-severity": "warning" })));

    assert.equal(tooltip().getAttribute("data-ui-tooltip-severity"), "warning");
    assert.equal(tooltip().getAttribute("data-ui-tooltip-accent"), null);

    const pin = anchor({}, "ui-graph__pin");

    real<HTMLElement>(pin).style.setProperty("--ui-tooltip-accent", "rgb(40, 120, 40)");
    tooltips.show(real(pin), "Result · Number");

    assert.equal(tooltip().getAttribute("data-ui-tooltip-severity"), null);
    assert.equal(tooltip().getAttribute("data-ui-tooltip-accent"), "");
    assert.equal(real<HTMLElement>(tooltip()).style.getPropertyValue("--ui-tooltip-accent"), "rgb(40, 120, 40)");

    tooltips.show(real(anchor({ "data-ui-tooltip": "Copy" })), "Copy");

    assert.equal(tooltip().getAttribute("data-ui-tooltip-severity"), null);
    assert.equal(tooltip().getAttribute("data-ui-tooltip-accent"), null);
    assert.equal(real<HTMLElement>(tooltip()).style.getPropertyValue("--ui-tooltip-accent"), "");
});

test("an unpainted validation marker places the tooltip 6 px off its enclosing field box with exact start/end alignment and zero arrow shift", () => {
    resetBody();

    const marker = FakeElement.of("ui-validation-message ui-validation-message--marker", {
        "data-ui-tooltip": "A line holds at least one server.",
        "data-ui-tooltip-placement": "top-end",
        "data-ui-tooltip-severity": "error"
    }, "span");
    const verdict = FakeElement.of("ui-data-grid__verdict ui-invalid", { "data-ui-tooltip-mark": "" }, "span").append(marker);

    verdict.rect = { left: 200, top: 300, width: 120, height: 24 };
    marker.rect = { left: 308, top: 304, width: 8, height: 8 };
    fakeDocument.body.append(verdict);

    // Ensure tooltip element exists and give it a realistic box before pinning.
    tooltips.show(real(anchor({ "data-ui-tooltip": "Warm" })), "Warm");
    tooltip().rect = { left: 0, top: 0, width: 180, height: 26 };

    pinTooltip(real(marker));

    // Top-end on [200..320, 300..324]: right edge aligns flush at 320 (`320 - 180 = 140`), bottom sits 6 px above 300 (`300 - 6 - 26 = 268`).
    assert.equal(tooltip().style.left, "140px");
    assert.equal(tooltip().style.top, "268px");

    marker.setAttribute("data-ui-tooltip-placement", "top-start");
    pinTooltip(real(marker));

    // Top-start on [200..320]: left edge aligns flush at 200 (`0 px` delta).
    assert.equal(tooltip().style.left, "200px");
    assert.equal(tooltip().style.top, "268px");
    tooltips.hide();
});

test("the compiled tooltip stylesheet keeps all four rounded corners, draws a 2 px inset vertical capsule bar, and renders no arrow tail", () => {
    assert.doesNotMatch(css, /border-top-left-radius:\s*0/);
    assert.doesNotMatch(css, /border-bottom-left-radius:\s*0/);
    assert.doesNotMatch(css, /\.ui-tooltip[^\n{]*::after/);
    assert.match(css, /@property --ui-tooltip-accent \{\s*syntax: "<color>";\s*inherits: false;\s*initial-value: transparent;\s*\}/);
    assert.match(css, /\.ui-tooltip:is\(\[data-ui-tooltip-severity\], \[data-ui-tooltip-accent\]\) \{\s*padding-left: 0\.875rem;\s*\}/);
    assert.match(css, /\.ui-tooltip:is\(\[data-ui-tooltip-severity\], \[data-ui-tooltip-accent\]\)::before \{[\s\S]*--ui-tooltip-accent: inherit;[\s\S]*top: 0\.25rem;\s*bottom: 0\.25rem;\s*left: 0\.375rem;\s*border-left: 2px solid var\(--ui-tooltip-accent\);\s*border-radius: 999px;/);
});
