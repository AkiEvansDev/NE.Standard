// Intrinsic wrapping for leading/trailing rows (`ContainerComponent.WrapEnds`, card headers with wide actions, and `EndsWrapEngine`):
// stays on one line while both parts fit, wraps the trailing block flush at the far edge when horizontal room runs short, and attaches
// resize observers only where a direct child carries a single-row vertical alignment hook (`AlignWithFieldBoxes`, `FirstLineOnControl`,
// `ControlOnTextLine`).

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, installFakeDom } from "./fake-dom.ts";

let observedCount = 0;
let disconnectedCount = 0;
const resizeCallbacks = new Map<Element, () => void>();

class FakeResizeObserver {
    private readonly callback: () => void;
    private target: Element | null = null;

    public constructor(callback: () => void) {
        this.callback = callback;
    }

    public observe(target: Element): void {
        this.target = target;
        observedCount++;
        resizeCallbacks.set(target, this.callback);
    }

    public disconnect(): void {
        if (this.target === null)
            return;

        disconnectedCount++;
        resizeCallbacks.delete(this.target);
        this.target = null;
    }
}

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, clearTimeout, innerWidth: 720, innerHeight: 1280 },
    matchMedia: (query: string) => ({ matches: 720 >= Number(/min-width: (\d+)px/.exec(query)?.[1] ?? 0), addEventListener: () => undefined, removeEventListener: () => undefined }),
    ResizeObserver: FakeResizeObserver
});

const { EndsWrapEngine, fitEndsWrap, needsEndsWrapState } = await import("../src/rendering/ends-wrap.ts");
const { fitGlyphEdges } = await import("../src/rendering/glyph-edge.ts");

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

function setRect(element: FakeElement, rect: { left: number; top: number; width: number; height: number }): void {
    element.getBoundingClientRect = () => ({
        ...rect,
        right: rect.left + rect.width,
        bottom: rect.top + rect.height
    } as DOMRect);
}

test("ends-wrap containers and card headers use flex-wrap with intrinsic start basis and right-aligned trailing end", () => {
    assert.match(css, /\.ui-container\[data-ui-ends-wrap\] \{\s*display: flex;\s*flex-wrap: wrap;\s*column-gap: 0\.75rem;\s*row-gap: 0\.5rem;/);
    assert.match(css, /\.ui-container\[data-ui-ends-wrap\] > \[data-ui-id\]:first-child \{\s*flex: 1 1 10rem;/);
    assert.match(css, /@supports \(flex-basis: calc-size\(max-content, size\)\) \{\s*\.ui-container\[data-ui-ends-wrap\] > \[data-ui-id\]:first-child \{\s*flex-basis: calc-size\(max-content, min\(size, 10rem\)\);/);
    assert.match(css, /\.ui-container\[data-ui-ends-wrap\] > \[data-ui-id\]:last-child:not\(:first-child\) \{\s*flex: 0 1 auto;\s*margin-inline-start: auto;\s*max-width: 100%;/);
    assert.match(css, /\.ui-card__header\[data-ui-ends-wrap\] \{\s*display: flex;\s*flex-wrap: wrap;/);
    assert.match(css, /\.ui-card__header\[data-ui-ends-wrap\] > \.ui-card__header-action \{\s*margin-left: 0;\s*flex: 0 1 auto;\s*margin-inline-start: auto;\s*max-width: 100%;/);
    assert.match(css, /\.ui-stack-panel--on-line-display \{[^}]*var\(--ui-text-display-line-height\)[^}]*align-items: center;/);
    assert.match(css, /\.ui-container\[data-ui-ends-wrap\]\[data-ui-ends-wrapped\] > \.ui-field-aligned\.ui-field-aligned\.ui-field-aligned\[data-ui-id\],\s*\.ui-container\[data-ui-ends-wrap\]\[data-ui-ends-wrapped\] > \.ui-stack-panel > \.ui-field-aligned\.ui-field-aligned\.ui-field-aligned\[data-ui-id\]:only-child \{[^}]*grid-template-rows: auto;[^}]*translate: none;/);
    assert.match(css, /\.ui-container\[data-ui-ends-wrap\]\[data-ui-ends-wrapped\] > \.ui-field-aligned\.ui-field-aligned\.ui-field-aligned\[data-ui-id\]:last-child:not\(:first-child\) \{\s*margin: var\(--ui-margin-xxl, var\(--ui-margin-xl, var\(--ui-margin-md, var\(--ui-margin-sm, var\(--ui-margin, 0 0 0 auto\)\)\)\)\);\s*\}/);
    assert.match(css, /\.ui-container\[data-ui-ends-wrap\]\[data-ui-ends-wrapped\] > \.ui-stack-panel > \.ui-slider:not\(\.ui-orientation--vertical\) > \.ui-slider__row\[data-ui-has-row-box\][^}]*min-height: var\(--ui-slider-row-floor, 1\.5rem\);/);
});

test("needsEndsWrapState matches direct and nested field alignment, sole slider row boxes, and pinned row-1 siblings", () => {
    const plain = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(
        FakeElement.of("ui-stack-panel"),
        FakeElement.of("ui-stack-panel")
    );
    const fieldAligned = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(
        FakeElement.of("ui-stack-panel"),
        FakeElement.of("ui-stack-panel ui-field-aligned")
    );
    const nestedFieldAligned = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(
        FakeElement.of("ui-stack-panel").append(FakeElement.of("ui-stack-panel ui-field-aligned")),
        FakeElement.of("ui-stack-panel")
    );
    const sliderRowBox = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(
        FakeElement.of("ui-stack-panel").append(FakeElement.of("ui-slider").append(FakeElement.of("ui-slider__row", { "data-ui-has-row-box": "" }))),
        FakeElement.of("ui-stack-panel")
    );
    const lineOn = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(
        FakeElement.of("ui-stack-panel ui-stack-panel--line-on-medium"),
        FakeElement.of("ui-stack-panel")
    );
    const onLine = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(
        FakeElement.of("ui-stack-panel"),
        FakeElement.of("ui-stack-panel ui-stack-panel--on-line-display")
    );
    const pinnedBody = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(
        FakeElement.of("ui-stack-panel"),
        FakeElement.of("ui-stack-panel")
    );
    FakeElement.of("ui-container").append(
        pinnedBody,
        FakeElement.of("ui-stack-panel ui-stack-panel--on-line-title")
    );

    assert.equal(needsEndsWrapState(plain as unknown as Element), false);
    assert.equal(needsEndsWrapState(fieldAligned as unknown as Element), true);
    assert.equal(needsEndsWrapState(nestedFieldAligned as unknown as Element), true);
    assert.equal(needsEndsWrapState(sliderRowBox as unknown as Element), true);
    assert.equal(needsEndsWrapState(lineOn as unknown as Element), true);
    assert.equal(needsEndsWrapState(onLine as unknown as Element), true);
    assert.equal(needsEndsWrapState(pinnedBody as unknown as Element), true);
});

test("fitEndsWrap and EndsWrapEngine observe alignment-hooked hosts, toggle data-ui-ends-wrapped on wrap, and clear orphan offsets when one side collapses", () => {
    observedCount = 0;
    disconnectedCount = 0;
    resizeCallbacks.clear();

    const plainStart = FakeElement.of("ui-stack-panel");
    const plainEnd = FakeElement.of("ui-stack-panel");
    const plainHost = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(plainStart, plainEnd);

    const fieldStart = FakeElement.of("ui-stack-panel");
    const fieldEnd = FakeElement.of("ui-stack-panel ui-field-aligned");
    const fieldHost = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(fieldStart, fieldEnd);

    setRect(fieldStart, { left: 0, top: 0, width: 240, height: 50 });
    setRect(fieldEnd, { left: 252, top: 0, width: 88, height: 50 });

    const root = FakeElement.of("root").append(plainHost, fieldHost);
    const engine = new EndsWrapEngine({ root: root as unknown as ParentNode });

    assert.equal(observedCount, 1, "plain ends rows attach zero resize observers");
    assert.equal(fieldHost.hasAttribute("data-ui-ends-wrapped"), false);

    // Narrow enough that the trailing control wraps onto row 2.
    setRect(fieldStart, { left: 0, top: 0, width: 220, height: 50 });
    setRect(fieldEnd, { left: 132, top: 58, width: 88, height: 32 });
    resizeCallbacks.get(fieldHost as unknown as Element)?.();

    assert.equal(fieldHost.hasAttribute("data-ui-ends-wrapped"), true);

    // Widened back onto a single row.
    setRect(fieldStart, { left: 0, top: 0, width: 320, height: 50 });
    setRect(fieldEnd, { left: 332, top: 0, width: 88, height: 50 });
    assert.equal(fitEndsWrap(fieldHost as unknown as Element), false);
    assert.equal(fieldHost.hasAttribute("data-ui-ends-wrapped"), false);

    // Leading captioned child collapses (`display: none`) -> sole trailing child clears its single-row field offset.
    setRect(fieldStart, { left: 0, top: 0, width: 0, height: 0 });
    setRect(fieldEnd, { left: 0, top: 0, width: 88, height: 32 });
    assert.equal(fitEndsWrap(fieldHost as unknown as Element), true);
    assert.equal(fieldHost.hasAttribute("data-ui-ends-wrapped"), true);

    // Both children zero-sized inside an unmounted/hidden ancestor -> not marked wrapped.
    setRect(fieldStart, { left: 0, top: 0, width: 0, height: 0 });
    setRect(fieldEnd, { left: 0, top: 0, width: 0, height: 0 });
    assert.equal(fitEndsWrap(fieldHost as unknown as Element), false);

    engine.dispose();
    assert.equal(disconnectedCount, 1);
});

test("fitGlyphEdges suppresses end overhang on ends-wrap actions before pinned chrome while keeping seam compensation", () => {
    const select = FakeElement.of("ui-select ui-input--small", { "data-ui-id": "1" });
    const copy = FakeElement.of("ui-button ui-button--ghost ui-button--small", { "data-ui-id": "2", "data-ui-text-icon": "" }, "button");
    const actions = FakeElement.of("ui-stack-panel ui-orientation--horizontal ui-stack-panel--glyph-end", { style: "--ui-stack-panel-spacing: 2px" }).append(select, copy);
    const body = FakeElement.of("ui-container", { "data-ui-ends-wrap": "" }).append(FakeElement.of("ui-stack-panel"), actions);
    const close = FakeElement.of("ui-button ui-button--ghost ui-button--small", { "data-ui-id": "3", "data-ui-text-icon": "" }, "button");
    const chrome = FakeElement.of("ui-stack-panel ui-orientation--horizontal ui-stack-panel--glyph-end", { style: "--ui-stack-panel-spacing: 2px" }).append(close);
    FakeElement.of("ui-container").append(body, chrome);

    fitGlyphEdges(actions as unknown as Element);
    fitGlyphEdges(chrome as unknown as Element);

    assert.equal(copy.getAttribute("data-ui-glyph-seam"), "inset", "framed-to-quiet seam inside ends body still receives inset spacing");
    assert.equal(copy.hasAttribute("data-ui-glyph-hang"), false, "inner ends action must not overhang into pinned close button");
    assert.equal(close.getAttribute("data-ui-glyph-hang"), "end", "outer pinned close button still hangs flush to band edge");
});
