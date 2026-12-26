// A change set lays out again only the windows it changed — a row's value in one, its rows, the component around it — since laying a
// window out measures it: a set that left a window alone leaves its spacers as they stand.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, clearTimeout },
    getComputedStyle: () => ({ getPropertyValue: () => "" })
});

const { ItemsWindowEngine } = await import("../src/items/items-window-engine.ts");

/** A window of two rows at offset 10 of 100, inside its component; laid out, a top spacer stands for the ten rows before it. */
function windowed(id: string): { readonly component: FakeElement; readonly host: FakeElement; readonly row: FakeElement } {
    const host = FakeElement.of("ui-items-view__host", {
        "data-ui-items-host": "",
        "data-ui-host-mode": "windowed",
        "data-ui-window-offset": "10",
        "data-ui-window-total": "100"
    });
    const rows = [0, 1].map(index => FakeElement.of("ui-items-view__item", { "data-ui-key": `${id}-${index}` }));

    for (const [index, row] of rows.entries())
        row.rect = { left: 0, top: index * 30, width: 400, height: 30 };

    host.append(...rows);
    host.rect = { left: 0, top: 0, width: 400, height: 600 };

    return { component: FakeElement.of("ui-items-view", { "data-ui-id": id }).append(host), host, row: rows[0] };
}

function spacerOf(host: FakeElement): FakeElement | undefined {
    return host.children.find(child => child.getAttribute("data-ui-window-spacer") === "top");
}

test("only the window a change set changed is laid out again, whether by a row of it or by the component around it", () => {
    const first = windowed("5");
    const second = windowed("6");

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(first.component, second.component);

    const engine = new ItemsWindowEngine({ root: real<ParentNode>(fakeDocument.body), requestWindow: async () => undefined });

    engine.sync([]);
    assert.equal(spacerOf(first.host), undefined);

    engine.sync([real<Element>(first.row)]);
    assert.equal(spacerOf(first.host)?.style.height, "300px");
    assert.equal(spacerOf(second.host), undefined);

    engine.sync([real<Element>(second.component)]);
    assert.equal(spacerOf(second.host)?.style.height, "300px");
});

test("a window a pushed change set emptied is asked for again, as after a command; not while a read is on its way, nor again over an empty source", async () => {
    const { component, host } = windowed("7");
    const asked: string[] = [];
    const answers: (() => void)[] = [];

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(component);

    const engine = new ItemsWindowEngine({
        root: real<ParentNode>(fakeDocument.body),
        requestWindow: request => {
            asked.push(request.anchor);

            return new Promise<void>(resolve => {
                answers.push(resolve);
            });
        }
    });

    // A set that changed a row of a window still holding rows asks for nothing.
    engine.sync([real<Element>(host.children[0])]);
    assert.deepEqual(asked, []);

    // The source dropped its window from a job's write: the set is no command's answer, so nothing else would ask again.
    host.children.length = 0;
    host.removeAttribute("data-ui-window-offset");
    engine.sync([real<Element>(host)]);
    assert.deepEqual(asked, ["Start"]);

    // The read's own answer lands while it is on its way: an empty one asks no second time.
    engine.sync([real<Element>(host)]);
    assert.deepEqual(asked, ["Start"]);

    // A command answered meanwhile decides again, after the read: over the empty window the read left, an empty source, it reads no
    // second time.
    engine.reconsider();
    answers[0]();
    await new Promise(resolve => setTimeout(resolve, 0));
    assert.deepEqual(asked, ["Start"]);
});

test("a feed anchored to its end that a change set emptied is read from its end, its newest rows", () => {
    const { component, host } = windowed("8");
    const asked: string[] = [];

    host.setAttribute("data-ui-scroll-anchor", "End");
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(component);

    const engine = new ItemsWindowEngine({
        root: real<ParentNode>(fakeDocument.body),
        requestWindow: request => {
            asked.push(request.anchor);

            return new Promise<void>(() => undefined);
        }
    });

    host.children.length = 0;
    host.removeAttribute("data-ui-window-offset");
    engine.sync([real<Element>(host)]);

    assert.deepEqual(asked, ["End"]);
});

test("an end-anchored feed invalidated during a command reveals the end window when it arrives instead of re-reading from offset 0", async () => {
    const { component, host } = windowed("9");
    const asked: string[] = [];
    const answers: (() => void)[] = [];

    host.setAttribute("data-ui-scroll-anchor", "End");
    Object.assign(host, { scrollHeight: 3000 });
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(component);

    const engine = new ItemsWindowEngine({
        root: real<ParentNode>(fakeDocument.body),
        requestWindow: request => {
            asked.push(request.anchor);

            return new Promise<void>(resolve => {
                answers.push(resolve);
            });
        }
    });

    // Invalidate() empties the host and starts the End read; the command's own reconsider() runs right after while it is empty.
    host.children.length = 0;
    host.removeAttribute("data-ui-window-offset");
    host.scrollTop = 0;
    engine.sync([real<Element>(host)]);
    engine.reconsider();

    // The End window arrives with offset 50 of 100 and no more after.
    const row0 = FakeElement.of("ui-items-view__item", { "data-ui-key": "9-50" });
    const row1 = FakeElement.of("ui-items-view__item", { "data-ui-key": "9-51" });
    row0.rect = { left: 0, top: 0, width: 400, height: 30 };
    row1.rect = { left: 0, top: 30, width: 400, height: 30 };
    host.append(row0, row1);
    host.setAttribute("data-ui-window-offset", "50");
    host.setAttribute("data-ui-window-total", "52");
    host.setAttribute("data-ui-window-more-before", "true");
    engine.sync([real<Element>(host)]);

    answers[0]();
    await new Promise(resolve => setTimeout(resolve, 0));

    assert.deepEqual(asked, ["End"]);
    assert.equal(host.scrollTop, 3000);
});

test("an end-anchored cursor feed standing at its end does not pull scrollTop backward when top rows trim or the viewport resizes", () => {
    let resizeCallback = null as (() => void) | null;
    const savedResize = globalThis.ResizeObserver;

    globalThis.ResizeObserver = class {
        public constructor(callback: () => void) {
            resizeCallback = callback;
        }

        public observe(): void {
        }

        public unobserve(): void {
        }

        public disconnect(): void {
        }
    } as unknown as typeof ResizeObserver;

    try {
        const host = FakeElement.of("ui-items-view__host", {
            "data-ui-items-host": "",
            "data-ui-host-mode": "windowed",
            "data-ui-scroll-anchor": "End",
            "data-ui-window-more-before": "true"
        });
        const r1 = FakeElement.of("ui-items-view__item", { "data-ui-key": "m1" });
        const r2 = FakeElement.of("ui-items-view__item", { "data-ui-key": "m2" });
        const r3 = FakeElement.of("ui-items-view__item", { "data-ui-key": "m3" });

        r1.rect = { left: 0, top: -200, width: 800, height: 200 };
        r2.rect = { left: 0, top: 0, width: 800, height: 300 };
        r3.rect = { left: 0, top: 300, width: 800, height: 300 };
        host.rect = { left: 0, top: 0, width: 800, height: 600 };
        host.scrollTop = 400;
        Object.assign(host, { scrollHeight: 1000 });

        const component = FakeElement.of("ui-items-view ui-items-view--indicator", { "data-ui-id": "42" }).append(host.append(r1, r2, r3));

        fakeDocument.body.replaceChildren(component);

        const engine = new ItemsWindowEngine({ root: real<ParentNode>(fakeDocument.body), requestWindow: async () => undefined });

        engine.noteShownRows();

        // Top row m1 trims (-200px) while a new reply row appends (+200px); `r2` shifted up in host coordinates, yet end-anchored scroll stays put.
        r1.remove();
        r2.rect = { left: 0, top: -200, width: 800, height: 300 };
        r3.rect = { left: 0, top: 100, width: 800, height: 300 };
        const r4 = FakeElement.of("ui-items-view__item", { "data-ui-key": "m4" });
        r4.rect = { left: 0, top: 400, width: 800, height: 200 };
        host.append(r4);

        engine.sync([real<Element>(host)]);
        assert.equal(host.scrollTop, 400);

        // Composer / virtual keyboard resize afterward must not replay any stale `shown` snapshot either.
        resizeCallback?.();
        assert.equal(host.scrollTop, 400);
    }
    finally {
        globalThis.ResizeObserver = savedResize;
    }
});

test("a windowed host starting hidden or empty keeps unrevealed until it has both non-zero viewport size and items", () => {
    let resizeCallback = null as (() => void) | null;
    const savedResize = globalThis.ResizeObserver;

    globalThis.ResizeObserver = class {
        public constructor(callback: () => void) {
            resizeCallback = callback;
        }

        public observe(): void {
        }

        public unobserve(): void {
        }

        public disconnect(): void {
        }
    } as unknown as typeof ResizeObserver;

    try {
        const host = FakeElement.of("ui-items-view__host", {
            "data-ui-items-host": "",
            "data-ui-host-mode": "windowed",
            "data-ui-scroll-anchor": "End",
            "data-ui-window-total": "0"
        });
        // Starts collapsed (`400 x 0`) and empty (`total = 0`): must keep `unrevealed = true`.
        host.rect = { left: 0, top: 0, width: 400, height: 0 };
        Object.assign(host, { scrollHeight: 0 });

        const component = FakeElement.of("ui-items-view", { "data-ui-id": "51" }).append(host);
        fakeDocument.body.replaceChildren(component);

        const asked: string[] = [];
        const engine = new ItemsWindowEngine({
            root: real<ParentNode>(fakeDocument.body),
            requestWindow: async request => {
                asked.push(request.anchor);
            }
        });

        engine.start();
        assert.deepEqual(asked, []);

        // Viewport opens to `400 x 300` while still empty: `unrevealed` stays armed until items arrive.
        host.rect = { left: 0, top: 0, width: 400, height: 300 };
        resizeCallback?.();
        assert.deepEqual(asked, []);

        // Server pushes initial end-anchored items at offset 0 (no `more-after`, `scrollHeight = 1200`): `sync` reveals end (`scrollTop = 1200`) instead of leaving `scrollTop = 0`.
        for (let i = 0; i < 4; i++) {
            const row = FakeElement.of("ui-items-view__item", { "data-ui-key": `e-${i}` });
            row.rect = { left: 0, top: i * 30, width: 400, height: 30 };
            host.append(row);
        }
        host.setAttribute("data-ui-window-offset", "0");
        host.setAttribute("data-ui-window-total", "4");
        Object.assign(host, { scrollHeight: 1200 });

        engine.sync([real<Element>(host)]);
        assert.equal(host.scrollTop, 1200);
        engine.dispose();
    }
    finally {
        globalThis.ResizeObserver = savedResize;
    }
});

test("programmatic ScrollToItem during a pending window read invalidates stale syncedScroll, and spacer shrink clamps preScroll.top", async () => {
    const { revealItem, letGoOfRow } = await import("../src/addressing/item-reveal.ts");
    const { component, host } = windowed("61");
    let releaseRead: (() => void) | null = null;

    host.rect = { left: 0, top: 0, width: 400, height: 100 };
    Object.assign(host, { scrollHeight: 3000 });
    fakeDocument.body.replaceChildren(component);

    const engine = new ItemsWindowEngine({
        root: real<ParentNode>(fakeDocument.body),
        requestWindow: () => new Promise<void>(resolve => {
            releaseRead = resolve;
        })
    });

    engine.start();

    // Begin an Offset read while window stands at offset 10 (`k0..k1`).
    const pending = engine.requestOffsetAsync(real<Element>(host), 10);

    // Server change set arrives during `pending`, capturing `syncedScroll` at the old scrollTop.
    host.scrollTop = 300;
    engine.noteShownRows();
    engine.sync([real<Element>(host)]);

    // Before `requestWindow` finishes, `ScrollToItem` (`revealItem`) moves `scrollTop` far away (outside offset 10..12) and then releases its hold.
    const row1 = host.children.find(child => child.getAttribute("data-ui-key") === "61-1")!;
    row1.rect = { left: 0, top: 1500, width: 400, height: 30 };
    assert.equal(revealItem(real<Element>(host), "61-1", "Start", "auto"), true);
    letGoOfRow(real<Element>(host));
    assert.equal(host.scrollTop, 1800);

    // When `requestWindow` resolves, `finally` must NOT reuse the stale `syncedScroll.top = 300` (which overlapped offset 10..12); reading live `1800` realigns back to `300`.
    host.setAttribute("data-ui-window-more-after", "true");
    const finish = releaseRead as (() => void) | null;
    finish?.();
    await pending;
    assert.equal(host.scrollTop, 300);

    // Now shrink the collection from 100 rows down to 2 rows (`offset = 0, total = 2`) with unmatching keys (`shownIndex < 0`) while `scrollTop` was `2400`:
    // `layout()` clamps post-spacer scroll to the new `[0, maxScrollTop]` range so `realign` sees the clamped top (`0`) overlaps `0..2`.
    host.scrollTop = 2400;
    Object.assign(host, { scrollHeight: 3000 });
    const fresh0 = FakeElement.of("ui-items-view__item", { "data-ui-key": "fresh-0" });
    const fresh1 = FakeElement.of("ui-items-view__item", { "data-ui-key": "fresh-1" });
    fresh0.rect = { left: 0, top: 0, width: 400, height: 30 };
    fresh1.rect = { left: 0, top: 30, width: 400, height: 30 };
    host.replaceChildren(fresh0, fresh1);
    host.setAttribute("data-ui-window-offset", "0");
    host.setAttribute("data-ui-window-total", "2");
    host.removeAttribute("data-ui-window-more-after");
    // Simulate TopSpacer (`300px`) + BottomSpacer (`2640px`) present before shrink so `postContentHeight = 3000 - 300 = 2700` or shrink from 2940 spacers:
    const topSpacer = FakeElement.of("", { "data-ui-window-spacer": "top" });
    topSpacer.style.height = "300px";
    const bottomSpacer = FakeElement.of("", { "data-ui-window-spacer": "bottom" });
    bottomSpacer.style.height = "2640px";
    host.append(topSpacer, bottomSpacer);

    // Track whether `realign` had to call `revealWindow`: at `offset = 0` non-end-anchored `windowTop` is `null`; with `offset = 1, total = 3` a stale `2400` would jump to `30`, whereas clamped `0` (`firstVisible = 0 <= 3, lastVisible = 4 >= 1`) leaves scroll untouched!
    host.setAttribute("data-ui-window-offset", "1");
    host.setAttribute("data-ui-window-total", "3");
    host.setAttribute("data-ui-window-more-after", "true");
    engine.sync([real<Element>(host)]);
    // Clamped `postContentHeight = 3000 + (30 - 300) + (0 - 2640) = 90 <= height (100)` -> `appliedScrollTop = 0`, which overlaps `offset = 1..3`, so `revealWindow` does NOT overwrite `host.scrollTop` with `30`!
    assert.equal(host.scrollTop, 2400);

    engine.dispose();
});

test("an ancestor-scrolled table window preserves negative host-relative scrollTop while its header remains in view", () => {
    const savedComputedStyle = globalThis.getComputedStyle;
    const scroller = FakeElement.of("ui-table__scroll");
    const header = FakeElement.of("ui-table__header");
    const host = FakeElement.of("ui-table__host", {
        "data-ui-items-host": "",
        "data-ui-host-viewport": "parent",
        "data-ui-host-mode": "windowed",
        "data-ui-window-offset": "2",
        "data-ui-window-total": "20"
    });
    const row0 = FakeElement.of("ui-table__row", { "data-ui-key": "r2" });
    const row1 = FakeElement.of("ui-table__row", { "data-ui-key": "r3" });

    // 40px sticky header above `host`; `scroller.scrollTop = 10` means `host`-relative `scroll.top = -30` (`minHostScrollTop = -40`).
    scroller.rect = { left: 0, top: 0, width: 400, height: 200 };
    Object.assign(scroller, { scrollHeight: 840, scrollTop: 10 });
    header.rect = { left: 0, top: -10, width: 400, height: 40 };
    host.rect = { left: 0, top: 30, width: 400, height: 600 };
    Object.assign(host, { scrollHeight: 600 });
    row0.rect = { left: 0, top: 90, width: 400, height: 30 };
    row1.rect = { left: 0, top: 120, width: 400, height: 30 };

    const topSpacer = FakeElement.of("", { "data-ui-window-spacer": "top" });
    topSpacer.style.height = "60px";
    host.append(topSpacer, row0, row1);
    scroller.append(header, host);

    const table = FakeElement.of("ui-table ui-scroll-x--auto", { "data-ui-id": "77" }).append(scroller);
    fakeDocument.body.replaceChildren(table);

    Object.assign(globalThis, {
        getComputedStyle: (el: FakeElement) => ({
            overflowY: el === scroller ? "auto" : "visible",
            rowGap: "0px",
            getPropertyValue: () => ""
        })
    });

    try {
        const engine = new ItemsWindowEngine({ root: real<ParentNode>(fakeDocument.body), requestWindow: async () => undefined });

        engine.sync([real<Element>(host)]);
        assert.equal(scroller.scrollTop, 10);

        engine.noteShownRows();
        // Shrink window offset from 2 (`60px` TopSpacer) to 1 (`30px` TopSpacer -> `moved = -30`, clamped to `minHostScrollTop = -40`, so `scroller.scrollTop` goes to `0`, NOT `+40`!).
        host.setAttribute("data-ui-window-offset", "1");
        engine.sync([real<Element>(host)]);

        assert.equal(scroller.scrollTop, 0);
        engine.dispose();
    }
    finally {
        Object.assign(globalThis, { getComputedStyle: savedComputedStyle });
    }
});
