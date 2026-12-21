// The overlay scrollbar's geometry: a scroller under a transform (a canvas's zoom) gets its thumb on its scaled box; a fixed popup's
// list is clipped by none of the boxes around it in the document; a horizontal thumb starts at its left end and drags on; a scroller that draws no bar on purpose gets no thumb; the pointer brings a bar in only near its edge; a
// scroller hanging the bar's room past its box stands its thumb there, seen through the clip margins of the boxes around it.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, fakeDocument, fakeWindow, fakeWindowGlobals, installFakeDom, real } from "./fake-dom.ts";

// Each element's computed style, as a test gives it; any other reads as a plain block that clips nothing.
const styles = new Map<FakeElement, Readonly<Record<string, string>>>();
const frames: (() => void)[] = [];
let resizeCallbacks: ((entries: readonly { target: Element }[]) => void)[] = [];

const testWindow = {
    ...fakeWindow,
    setTimeout,
    clearTimeout,
    matchMedia: () => ({ matches: true, addEventListener: () => undefined, removeEventListener: () => undefined }),
    requestAnimationFrame: (callback: () => void) => {
        frames.push(callback);
        return frames.length;
    },
    cancelAnimationFrame: () => {
        frames.length = 0;
    }
};

installFakeDom({
    ...fakeWindowGlobals,
    window: testWindow,
    matchMedia: testWindow.matchMedia,
    requestAnimationFrame: testWindow.requestAnimationFrame,
    cancelAnimationFrame: testWindow.cancelAnimationFrame,
    ResizeObserver: class {
        public constructor(callback: (entries: readonly { target: Element }[]) => void) {
            resizeCallbacks.push(callback);
        }

        public observe(): void {}

        public unobserve(): void {}

        public disconnect(): void {}
    },
    MutationObserver: class {
        public observe(): void {}

        public disconnect(): void {}
    },
    getComputedStyle: (element: FakeElement) => {
        const style = { overflowX: "visible", overflowY: "visible", position: "static", ...styles.get(element) };

        return { ...style, getPropertyValue: (name: string) => style[name as keyof typeof style] ?? "" };
    }
});

fakeDocument.documentElement.rect = { left: 0, top: 0, width: 1000, height: 800 };

const { OverlayScrollbarEngine, barBox, canScroll, clientBox, dragScroll, nearsBar, thumbBox, visibleBox, writeBoxStyle } = await import("../src/interactions/overlay-scrollbar-engine.ts");

/** A scroller laid out `width` by `height`, holding `scrollWidth` by `scrollHeight`, drawn on the viewport at `rect`. */
function scroller(rect: { left: number; top: number; width: number; height: number }, laidOut: { width: number; height: number }, held: { width: number; height: number }, style: Readonly<Record<string, string>> = {}): FakeElement {
    const element = FakeElement.of("scroller");

    element.rect = rect;
    Object.defineProperty(element, "offsetWidth", { value: laidOut.width });
    Object.defineProperty(element, "offsetHeight", { value: laidOut.height });
    Object.defineProperty(element, "clientWidth", { value: laidOut.width, configurable: true });
    Object.defineProperty(element, "clientHeight", { value: laidOut.height });
    Object.assign(element, { scrollWidth: held.width, scrollHeight: held.height });
    styles.set(element, { overflowX: "auto", overflowY: "auto", ...style });

    return element;
}

test("a scroller under a zoom of a half gets its thumb on the box it is drawn in, not on the one it is laid out in", () => {
    const editor = scroller({ left: 100, top: 50, width: 100, height: 60 }, { width: 200, height: 120 }, { width: 200, height: 480 });
    const client = clientBox(real(editor));

    assert.deepEqual([client.left, client.top, client.right, client.bottom], [100, 50, 200, 110]);

    // The vertical thumb stands at the drawn right edge, its track the drawn height less the insets.
    const thumb = thumbBox(real(editor), "y", client, false);

    assert.equal(thumb.left, 200 - 12);
    assert.equal(thumb.top, 54);
    assert.equal(thumb.height, 24);
});

test("a fixed popup's list is clipped by the viewport alone, not by the boxes around it in the document", () => {
    const card = FakeElement.of("card");
    const list = scroller({ left: 0, top: 300, width: 200, height: 200 }, { width: 200, height: 200 }, { width: 200, height: 600 }, { position: "fixed" });

    card.rect = { left: 0, top: 0, width: 400, height: 320 };
    styles.set(card, { overflowX: "hidden", overflowY: "hidden" });
    card.append(list);
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(card);

    assert.equal(visibleBox(real(list))?.height, 200);

    // The same list in the card's flow is cut by the card.
    styles.set(list, { overflowX: "auto", overflowY: "auto" });

    assert.equal(visibleBox(real(list))?.height, 20);
});

test("a list hanging the bar's room past its box stands its thumb there, seen as far as the boxes around it clip with a margin", () => {
    const column = FakeElement.of("column");
    const list = scroller({ left: 0, top: 0, width: 292, height: 400 }, { width: 292, height: 400 }, { width: 280, height: 1200 }, { "--ui-scroll-hung": "12px" });

    // Its end border is the hung room: the scrollport is 280 wide in a box of 292.
    Object.defineProperty(list, "clientWidth", { value: 280 });

    column.rect = { left: 0, top: 0, width: 280, height: 400 };
    styles.set(column, { overflowX: "clip", overflowY: "clip", overflowClipMargin: "12px" });
    column.append(list);
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(column);

    // The rows end at 280, where the column's other children do; the thumb stands in the 12 past it.
    assert.equal(barBox(real(list)).right, 292);
    assert.equal(thumbBox(real(list), "y", barBox(real(list)), false).left, 280);
    assert.equal(visibleBox(real(list))?.right, 292);

    // A box clipping with `hidden` takes no margin, and cuts the hung room off; one clipping only down lets it through across.
    styles.set(column, { overflowX: "hidden", overflowY: "hidden", overflowClipMargin: "12px" });
    assert.equal(visibleBox(real(list))?.right, 280);

    styles.set(column, { overflowX: "visible", overflowY: "clip", overflowClipMargin: "0px" });
    assert.equal(visibleBox(real(list))?.right, 292);
});

test("a horizontal thumb starts at its left end, and a drag to the right scrolls on", () => {
    const strip = scroller({ left: 0, top: 0, width: 400, height: 100 }, { width: 400, height: 100 }, { width: 1600, height: 100 });
    const client = clientBox(real(strip));
    const start = thumbBox(real(strip), "x", client, false);

    assert.equal(start.left, 4);

    strip.scrollLeft = 1200;

    const end = thumbBox(real(strip), "x", client, false);

    assert.equal(end.left + end.width, 400 - 4);

    // Held at 100 and pulled 10 pixels to the right at 4 scroll pixels a pixel: 40 on.
    assert.equal(dragScroll(100, 10, 4), 140);
});

test("a scroller that draws no bar on purpose gets no thumb; one that only holds more than it shows does", () => {
    const column = scroller({ left: 0, top: 0, width: 60, height: 200 }, { width: 60, height: 200 }, { width: 60, height: 900 }, { "--ui-overlay-thumb": " none" });
    const list = scroller({ left: 0, top: 0, width: 60, height: 200 }, { width: 60, height: 200 }, { width: 60, height: 900 });
    const clipped = scroller({ left: 0, top: 0, width: 60, height: 200 }, { width: 60, height: 200 }, { width: 60, height: 900 }, { overflowY: "hidden" });

    assert.equal(canScroll(real(column), "y"), false);
    assert.equal(canScroll(real(list), "y"), true);
    assert.equal(canScroll(real(list), "x"), false);
    assert.equal(canScroll(real(clipped), "y"), false);
});

test("a pointer brings the bar in near the edge it stands at, not over the words in the middle of the scroller", () => {
    const view = { left: 100, top: 50, right: 500, bottom: 450, width: 400, height: 400 };

    // Over the strip, and a little short of it.
    assert.equal(nearsBar({ x: 495, y: 200 }, view, "y"), true);
    assert.equal(nearsBar({ x: 475, y: 200 }, view, "y"), true);
    // Over the words, past the scroller, or beyond its ends.
    assert.equal(nearsBar({ x: 300, y: 200 }, view, "y"), false);
    assert.equal(nearsBar({ x: 505, y: 200 }, view, "y"), false);
    assert.equal(nearsBar({ x: 495, y: 460 }, view, "y"), false);
    assert.equal(nearsBar({ x: 105, y: 200 }, view, "y"), false);
    // The bar across stands at the bottom.
    assert.equal(nearsBar({ x: 300, y: 440 }, view, "x"), true);
    assert.equal(nearsBar({ x: 300, y: 300 }, view, "x"), false);
});

test("the thumb runs the full track between the insets", () => {
    const list = scroller({ left: 0, top: 0, width: 200, height: 300 }, { width: 200, height: 300 }, { width: 200, height: 900 });
    const client = clientBox(real(list));

    assert.equal(thumbBox(real(list), "y", client, false).top, 4);

    list.scrollTop = 600;
    const end = thumbBox(real(list), "y", client, false);

    assert.equal(end.top + end.height, 300 - 4);
});

test("a table's upright bar runs beside its rows, under the header sticking over them and over a footer, as its scroll padding says", () => {
    const table = scroller({ left: 0, top: 0, width: 600, height: 400 }, { width: 600, height: 400 }, { width: 600, height: 2000 }, { scrollPaddingTop: "40px", scrollPaddingBottom: "32px" });
    const client = clientBox(real(table));
    const thumb = thumbBox(real(table), "y", client, false);

    // The header's 40 px and the bar's 4 px inset above the thumb.
    assert.equal(thumb.top, 40 + 4);

    table.scrollTop = 1600;
    const end = thumbBox(real(table), "y", client, false);

    // The footer's 32 px and the bar's 4 px inset under the thumb.
    assert.equal(end.top + end.height, 400 - 32 - 4);
});

test("a rounded clipping box pulls the thumb's ends 2px clear of its inner corner arc, and leaves interior edges at the base inset", () => {
    const field = FakeElement.of("ui-code-input__field");

    field.rect = { left: 0, top: 0, width: 400, height: 151 };
    Object.defineProperty(field, "clientLeft", { value: 1 });
    Object.defineProperty(field, "clientTop", { value: 1 });
    Object.defineProperty(field, "clientWidth", { value: 398 });
    Object.defineProperty(field, "clientHeight", { value: 149 });
    styles.set(field, { overflowX: "hidden", overflowY: "hidden", borderTopRightRadius: "12px", borderBottomRightRadius: "12px", borderBottomLeftRadius: "12px" });

    // Inside header of 36 px above the scroller, no status bar below: top keeps the 4 px base inset, bottom stops 8 px (`11 - 3`) above the inner border.
    const editor = scroller({ left: 1, top: 37, width: 398, height: 113 }, { width: 398, height: 113 }, { width: 398, height: 452 });

    field.append(editor);
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(field);

    const client = clientBox(real(editor));

    assert.equal(thumbBox(real(editor), "y", client, false).top, 37 + 4);

    editor.scrollTop = 339;
    const bottom = thumbBox(real(editor), "y", client, false);

    assert.equal(bottom.top + bottom.height, 150 - 8);

    // With a 24 px status bar below the scroller, the bottom edge no longer meets the corner arc and keeps the 4 px base inset.
    const withStatus = scroller({ left: 1, top: 37, width: 398, height: 89 }, { width: 398, height: 89 }, { width: 398, height: 356 });

    field.replaceChildren(withStatus);
    withStatus.scrollTop = 267;
    const aboveStatus = thumbBox(real(withStatus), "y", clientBox(real(withStatus)), false);

    assert.equal(aboveStatus.top + aboveStatus.height, 126 - 4);

    // A left pane inside the same rounded card stands far from the right corner arc, so its bottom inset stays 4 px too.
    const leftPane = scroller({ left: 1, top: 1, width: 180, height: 149 }, { width: 180, height: 149 }, { width: 180, height: 596 });

    field.replaceChildren(leftPane);
    leftPane.scrollTop = 447;
    const leftBottom = thumbBox(real(leftPane), "y", clientBox(real(leftPane)), false);

    assert.equal(leftBottom.top + leftBottom.height, 150 - 4);
});

test("a resizable text area keeps its thumbs clear of the lower-right resize grip, while a non-resizable one uses the base inset", () => {
    const fixed = scroller({ left: 0, top: 0, width: 300, height: 120 }, { width: 300, height: 120 }, { width: 300, height: 480 }, { resize: "none", borderTopRightRadius: "6px", borderBottomRightRadius: "6px" });

    fixed.scrollTop = 360;
    const fixedEnd = thumbBox(real(fixed), "y", clientBox(real(fixed)), false);

    assert.equal(fixedEnd.top + fixedEnd.height, 120 - 4);

    const resizable = scroller({ left: 0, top: 0, width: 300, height: 120 }, { width: 300, height: 120 }, { width: 900, height: 480 }, { resize: "vertical", borderTopRightRadius: "6px", borderBottomRightRadius: "6px" });

    resizable.scrollTop = 360;
    const verticalEnd = thumbBox(real(resizable), "y", clientBox(real(resizable)), false);

    assert.equal(verticalEnd.top + verticalEnd.height, 120 - 14);

    resizable.scrollLeft = 600;
    const horizontalEnd = thumbBox(real(resizable), "x", clientBox(real(resizable)), false);

    assert.equal(horizontalEnd.left + horizontalEnd.width, 300 - 14);
});

test("writeBoxStyle skips unchanged coordinates and sub-centipixel jitter while updating only changed axes", () => {
    const part = FakeElement.of("ui-overlay-scrollbar__thumb");

    assert.equal(writeBoxStyle(real(part), 12, 4, 8, 64), 4);
    assert.equal(part.style.left, "12px");
    assert.equal(part.style.height, "64px");

    // Identical geometry or IEEE-754 float noise under 0.005px performs zero style writes.
    assert.equal(writeBoxStyle(real(part), 12.0000000001, 4, 8, 64), 0);

    // Changing only thumb height during an accordion expand writes 1 property instead of 4.
    assert.equal(writeBoxStyle(real(part), 12, 4, 8, 48), 1);
    assert.equal(part.style.height, "48px");
});

test("content resizes inside a scroller skip rAF and layout reads while hidden, then refresh from cached track bounds when shown", () => {
    resizeCallbacks = [];
    frames.length = 0;

    const list = scroller({ left: 0, top: 0, width: 400, height: 400 }, { width: 400, height: 400 }, { width: 400, height: 800 });
    const content = FakeElement.of("content");

    list.append(content);
    fakeDocument.documentElement.children.length = 0;
    fakeDocument.documentElement.append(fakeDocument.body);
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(list);

    const engine = new OverlayScrollbarEngine(real<Document>(fakeDocument));
    const notifyResize = resizeCallbacks.at(-1)!;
    let rectReads = 0;
    const baseGetRect = list.getBoundingClientRect.bind(list);

    list.getBoundingClientRect = () => {
        rectReads++;
        return baseGetRect();
    };

    try {
        // Pointer enters over the middle of the scroller: picks and measures once, keeping the bar hidden.
        content.dispatchEvent(Object.assign(new FakeEvent("pointermove"), { pointerType: "mouse", clientX: 200, clientY: 200 }));
        assert.equal(frames.length, 1);
        frames.splice(0)[0]();

        const yBox = fakeDocument.body.querySelector(".ui-overlay-scrollbar__box--y")!;
        const yThumb = fakeDocument.body.querySelector(".ui-overlay-scrollbar__thumb--y")!;

        assert.equal(yBox.classes.has("ui-overlay-scrollbar--shown"), false);
        assert.equal(yThumb.style.height, "196px");
        rectReads = 0;

        // Content folds taller while the bar is hidden: zero rAF frames scheduled and zero getBoundingClientRect calls.
        Object.assign(list, { scrollHeight: 1600 });
        notifyResize([{ target: real(content) }]);
        assert.equal(frames.length, 0);
        assert.equal(rectReads, 0);

        // Moving near the right edge lazily schedules one refresh frame before showing the updated thumb.
        content.dispatchEvent(Object.assign(new FakeEvent("pointermove"), { pointerType: "mouse", clientX: 394, clientY: 200 }));
        assert.equal(frames.length, 1);
        frames.splice(0)[0]();
        assert.equal(yBox.classes.has("ui-overlay-scrollbar--shown"), true);
        assert.equal(yThumb.style.height, "98px");
        rectReads = 0;

        // While shown, content-only ResizeObserver ticks update thumb height directly along the cached track with zero rAF or rect reads.
        Object.assign(list, { scrollHeight: 800 });
        notifyResize([{ target: real(content) }]);
        assert.equal(frames.length, 0);
        assert.equal(rectReads, 0);
        assert.equal(yThumb.style.height, "196px");

        // Folding below overflow clears view and near; unfolding again while hidden wakes on pointermove even over the same target.
        Object.assign(list, { scrollHeight: 300 });
        notifyResize([{ target: real(content) }]);
        assert.equal(frames.length, 1);
        frames.splice(0)[0]();
        assert.equal(yBox.classes.has("ui-overlay-scrollbar--shown"), false);
        rectReads = 0;

        Object.assign(list, { scrollHeight: 800 });
        notifyResize([{ target: real(content) }]);
        assert.equal(frames.length, 0);
        assert.equal(rectReads, 0);

        content.dispatchEvent(Object.assign(new FakeEvent("pointermove"), { pointerType: "mouse", clientX: 395, clientY: 202 }));
        assert.equal(frames.length, 1);
        frames.splice(0)[0]();
        assert.equal(yBox.classes.has("ui-overlay-scrollbar--shown"), true);
        assert.equal(yThumb.style.height, "196px");
    }
    finally {
        engine.dispose();
    }
});
