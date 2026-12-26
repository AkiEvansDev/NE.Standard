// A virtualized host holds every item's value and draws only the rows in view and around them, spacers for the rest. A row holding
// the focus stays drawn when it scrolls out of that range — between two spacers, where it belongs, so an editor and its draft stay with
// it — and goes at a pass a task after the focus left it, so the keyboard's next row is the one after it; a change of its item keeps it
// as drawn until then. The items it holds carry a version a package's totals are read again by, moved by every change to them and never
// by a scroll.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeInput, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";
import type { ItemsVirtualizationEngineOptions } from "../src/items/items-virtualization-engine.ts";

// The tasks the engine put off, run when a test says; none is counted as scheduled, so every scroll lays the rows out at once.
const timers: (() => void)[] = [];

installFakeDom({
    window: {
        addEventListener: () => undefined,
        setTimeout: (callback: () => void) => {
            timers.push(callback);
            return 0;
        },
        requestAnimationFrame: () => 0
    },
    getComputedStyle: () => ({ rowGap: "0px", columnGap: "0px", paddingTop: "0px", paddingLeft: "0px", paddingRight: "0px" }),
    MutationObserver: class {
        public observe(): void {
        }
    }
});

const { ItemsVirtualizationEngine } = await import("../src/items/items-virtualization-engine.ts");
const { setRowFocus } = await import("../src/interactions/row-cursor.ts");
const { ItemsSelectionEngine } = await import("../src/interactions/items-selection-engine.ts");

function runTimers(): void {
    for (const callback of timers.splice(0))
        callback();
}

type Engine = InstanceType<typeof ItemsVirtualizationEngine>;

/** A vertical list of `count` items, ten rows of the default height in view, each row holding a field; drawn once. */
function scene(count: number): { readonly host: FakeElement; readonly engine: Engine } {
    const items = Array.from({ length: count }, (_, index) => ({ key: `k${index}`, item: { Id: `k${index}` } }));
    const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
    const page = FakeElement.of("page").append(FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", { "data-ui-id": "7" }).append(host));

    host.rect = { left: 0, top: 0, width: 300, height: 320 };
    fakeDocument.body.replaceChildren(page);

    const engine = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
        root: page,
        metadata: { getItemValues: () => items, getItemsTemplateMetadata: () => undefined, getItemsFilterSortMetadata: () => undefined },
        templates: { getGroupTemplate: () => undefined, getEmptyTemplate: () => undefined },
        renderer: {
            getAncestorStack: () => [],
            renderItem: (_componentId: number, _item: unknown, key: string) => FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(new FakeInput())
        },
        state: {},
        dom: { invalidate: () => undefined }
    }));

    engine.sync(real<Element>(host));

    return { host, engine };
}

/** The host's children as the reader's order: a row by its key, a spacer by its place and height. */
function layoutOf(host: FakeElement): string[] {
    return host.children.map(child => child.getAttribute("data-ui-key") ?? `${child.getAttribute("data-ui-window-spacer")} ${String(child.style.height)}`);
}

function scrollTo(host: FakeElement, engine: Engine, top: number): void {
    host.scrollTop = top;
    engine.sync(real<Element>(host));
}

test("a row holding the focus stays drawn, its field focused, between two spacers where it belongs, as the reader scrolls far away", () => {
    const { host, engine } = scene(200);
    const row = host.children.find(child => child.getAttribute("data-ui-key") === "k2")!;
    const field = row.children[0];

    field.focus();
    scrollTo(host, engine, 3200);

    // Rows 94 to 115 are drawn; k2 stands after the two rows above it, and the spacer between stands for rows 3 to 93.
    assert.deepEqual(layoutOf(host).slice(0, 4), ["top 64px", "k2", "focus 2912px", "k94"]);
    assert.equal(host.children.includes(row), true);
    assert.equal(fakeDocument.activeElement, field);

    // Back at the top, the row is one of the range again, the same element.
    scrollTo(host, engine, 0);

    assert.deepEqual(layoutOf(host).slice(0, 4), ["k0", "k1", "k2", "k3"]);
    assert.equal(host.children[2], row);
});

test("a row the focus left goes at the next pass, and a row scrolled away below the range holding the focus stays after it", () => {
    const { host, engine } = scene(200);
    const row = host.children.find(child => child.getAttribute("data-ui-key") === "k2")!;

    row.children[0].focus();
    scrollTo(host, engine, 3200);
    row.children[0].blur();
    scrollTo(host, engine, 3232);

    assert.equal(host.children.includes(row), false);
    assert.equal(layoutOf(host)[0], "top 3040px");

    // Focused far down, then scrolled back to the top: it stands after the rows drawn, before the spacer for the rows after it.
    scrollTo(host, engine, 6000);

    const low = host.children.find(child => child.getAttribute("data-ui-key") === "k190")!;

    low.children[0].focus();
    scrollTo(host, engine, 0);

    assert.deepEqual(layoutOf(host).slice(-3), ["focus 5568px", "k190", "bottom 288px"]);
});

test("the items' version moves with every change to what the host holds or shows, never with a scroll", () => {
    const { host, engine } = scene(200);
    const at = real<Element>(host);
    const versions: (number | null)[] = [engine.itemsVersion(at)];
    const stamped: (string | null)[] = [host.getAttribute("data-ui-items-version")];
    const step = (change: () => void): void => {
        change();
        versions.push(engine.itemsVersion(at));
        stamped.push(host.getAttribute("data-ui-items-version"));
    };

    // The reader scrolls: the engine lays the rows out again, as it does on every scroll event.
    step(() => {
        host.scrollTop = 3200;
        host.dispatchEvent(new FakeEvent("scroll"));
    });
    step(() => engine.insert(at, "n1", { Id: "n1" }, 0));
    step(() => engine.updateValue(at, "k5", [{ kind: "property", name: "Title" }], "Five"));
    step(() => engine.remove(at, ["k6"]));
    step(() => engine.sync(at));

    assert.equal(engine.itemsVersion(real<Element>(FakeElement.of("ui-items-view__host"))), null);
    assert.equal(host.children.some(child => child.getAttribute("data-ui-key") === "k100"), true);
    assert.deepEqual(versions.map((version, index) => index === 0 ? "start" : version === versions[index - 1] ? "same" : "moved"), ["start", "same", "moved", "moved", "moved", "moved"]);
    assert.deepEqual(stamped, versions.map(version => String(version)));
});

test("a cursor row scrolled out takes its name off the list, which names the row again once it is drawn back", () => {
    const { host, engine } = scene(200);
    const root = host.parentElement!;
    const rows = host.children.filter(child => child.hasAttribute("data-ui-key"));

    setRowFocus(real<HTMLElement>(root), real<HTMLElement[]>(rows), real<HTMLElement>(rows[2]), null, false);

    assert.equal(root.getAttribute("aria-activedescendant"), rows[2].id);

    scrollTo(host, engine, 3200);

    // A reader would be pointed at a row no longer on the page.
    assert.equal(root.hasAttribute("aria-activedescendant"), false);
    assert.equal(root.getAttribute("data-ui-row-cursor-waits"), "k2");

    scrollTo(host, engine, 0);

    const back = host.children.find(child => child.getAttribute("data-ui-key") === "k2")!;

    assert.notEqual(back, rows[2]);
    assert.equal(root.getAttribute("aria-activedescendant"), back.id);
});

test("a rule leaving out the cursor's row names the row the cursor moves to, never the one left out", () => {
    const { host, engine } = scene(200);
    const root = host.parentElement!;

    scrollTo(host, engine, 4800);

    const rows = host.children.filter(child => child.hasAttribute("data-ui-key"));
    const cursor = rows.find(child => child.getAttribute("data-ui-key") === "k152")!;

    setRowFocus(real<HTMLElement>(root), real<HTMLElement[]>(rows), real<HTMLElement>(cursor), null, false);
    root.append(FakeElement.of("", { "data-ui-items-query": JSON.stringify({ filters: [{ itemProperty: "Id", operator: "Equal", value: "k199" }] }) }));
    engine.sync(real<Element>(host));

    const moved = host.children.find(child => child.getAttribute("data-ui-key") === "k199")!;

    assert.equal(host.children.includes(cursor), false);
    assert.equal(moved.hasAttribute("data-ui-row-focus"), true);
    assert.equal(root.getAttribute("aria-activedescendant"), moved.id);
});

test("a row held for the focus goes a task after the focus left it, and Down from its cursor reaches the row after it, not the first drawn", () => {
    const { host, engine } = scene(200);
    const root = host.parentElement!;
    const rows = host.children.filter(child => child.hasAttribute("data-ui-key"));
    const row = rows[2];

    new ItemsSelectionEngine(real({ root: root.parentElement, rows: engine }));
    setRowFocus(real<HTMLElement>(root), real<HTMLElement[]>(rows), real<HTMLElement>(row), null, false);
    // An editor open in the row, and the reader scrolled far away from it.
    row.children[0].focus();
    scrollTo(host, engine, 3200);
    // Escape: the editor hands the keyboard back to the list, whose own engines hear the focus leave first.
    root.focus();

    assert.equal(host.children.includes(row), true);
    runTimers();
    assert.equal(host.children.includes(row), false);
    assert.equal(root.getAttribute("data-ui-row-cursor-waits"), "k2");

    root.dispatchEvent(Object.assign(new FakeKeyboardEvent("ArrowDown", root), { altKey: false, ctrlKey: false, metaKey: false, shiftKey: false }));

    assert.equal(root.querySelector("[data-ui-row-focus]")?.getAttribute("data-ui-key"), "k3");
});

test("the row holding the focus keeps its editor through a whole new item, a replace and a refill, and is drawn anew once the focus left", () => {
    const { host, engine } = scene(200);
    const at = real<Element>(host);
    const rowOf = (): FakeElement | undefined => host.children.find(child => child.getAttribute("data-ui-key") === "k2");
    const row = rowOf()!;
    const field = row.children[0];

    field.focus();

    engine.updateValue(at, "k2", [], { Id: "k2", Title: "Two" });
    engine.sync(at);
    engine.replace(at, "k2", "k2", { Id: "k2", Title: "Second" }, null);
    engine.sync(at);
    engine.refill(at, Array.from({ length: 200 }, (_, index) => ({ key: `k${index}`, item: index === 2 ? { Id: "k2", Title: "Third" } : { Id: `k${index}` } })));
    engine.sync(at);

    assert.equal(rowOf(), row);
    assert.equal(fakeDocument.activeElement, field);

    field.blur();
    runTimers();

    assert.notEqual(rowOf(), undefined);
    assert.notEqual(rowOf(), row);
});

test("a virtualized list's drawn rows say where each stands in the whole set, as a windowed one's do, after a scroll too", () => {
    const { host, engine } = scene(100);
    const places = (): string[][] => host.children.filter(child => child.hasAttribute("data-ui-key")).map(row => [row.getAttribute("data-ui-key") ?? "", row.getAttribute("aria-posinset") ?? "", row.getAttribute("aria-setsize") ?? ""]);

    assert.deepEqual(places()[0], ["k0", "1", "100"]);

    scrollTo(host, engine, 32 * 50);

    const [first] = places();

    assert.ok(first !== undefined && first[0] !== "k0");
    assert.equal(first[1], String(Number(first[0].slice(1)) + 1));
    assert.ok(places().every(([, , size]) => size === "100"));
});

test("scrolling a 10,000-row virtualized list renders only the visible window and sizes spacers without scanning off-screen rows", () => {
    let renderedCount = 0;
    const items = Array.from({ length: 10000 }, (_, index) => ({ key: `k${index}`, item: { Id: `k${index}` } }));
    const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
    const page = FakeElement.of("page").append(FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", { "data-ui-id": "7" }).append(host));

    host.rect = { left: 0, top: 0, width: 300, height: 320 };
    fakeDocument.body.replaceChildren(page);

    const engine = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
        root: page,
        metadata: { getItemValues: () => items, getItemsTemplateMetadata: () => undefined, getItemsFilterSortMetadata: () => undefined },
        templates: { getGroupTemplate: () => undefined, getEmptyTemplate: () => undefined },
        renderer: {
            getAncestorStack: () => [],
            renderItem: (_componentId: number, _item: unknown, key: string) => {
                renderedCount++;
                return FakeElement.of("ui-items-view__item", { "data-ui-key": key });
            }
        },
        state: {},
        dom: { invalidate: () => undefined }
    }));

    engine.sync(real<Element>(host));
    renderedCount = 0;

    // Scroll straight to row 5,000 (160,000 px): rows 4,994..5,015 (22 rows) are drawn.
    host.scrollTop = 32 * 5000;
    host.dispatchEvent(new FakeEvent("scroll"));

    assert.equal(renderedCount, 22);
    assert.equal(layoutOf(host)[0], `top ${32 * 4994}px`);
    assert.equal(layoutOf(host)[1], "k4994");
    assert.equal(layoutOf(host).at(-2), "k5015");
    assert.equal(layoutOf(host).at(-1), `bottom ${32 * (10000 - 5016)}px`);
});

test("a virtualized host re-observes on reconnect and recomputes spacers when a mounted row changes height inline", () => {
    const observed = new Set<FakeElement>();
    const callbacks: ((entries: { readonly target: FakeElement }[]) => void)[] = [];
    const frames: (() => void)[] = [];
    const originalResizeObserver = (globalThis as Record<string, unknown>).ResizeObserver;
    const originalRaf = window.requestAnimationFrame;

    (globalThis as Record<string, unknown>).ResizeObserver = class {
        public constructor(callback: (entries: { readonly target: FakeElement }[]) => void) {
            callbacks.push(callback);
        }

        public observe(target: FakeElement): void {
            observed.add(target);
        }

        public unobserve(target: FakeElement): void {
            observed.delete(target);
        }

        public disconnect(): void {
            observed.clear();
        }
    };
    window.requestAnimationFrame = (callback: FrameRequestCallback): number => {
        frames.push(() => callback(0));
        return 1;
    };

    try {
        const items = Array.from({ length: 50 }, (_, index) => ({ key: `k${index}`, item: { Id: `k${index}` } }));
        const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
        const wrapper = FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", { "data-ui-id": "17" }).append(host);
        const page = FakeElement.of("page").append(wrapper);

        host.rect = { left: 0, top: 0, width: 300, height: 160 };
        fakeDocument.body.replaceChildren(page);

        const engine = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
            root: page,
            metadata: { getItemValues: () => items, getItemsTemplateMetadata: () => undefined, getItemsFilterSortMetadata: () => undefined },
            templates: { getGroupTemplate: () => undefined, getEmptyTemplate: () => undefined },
            renderer: {
                getAncestorStack: () => [],
                renderItem: (_componentId: number, _item: unknown, key: string) => {
                    const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key });
                    row.rect = { left: 0, top: 0, width: 300, height: 40 };
                    return row;
                }
            },
            state: {},
            dom: { invalidate: () => undefined }
        }));

        engine.sync(real<Element>(host));

        const firstRow = host.children.find(child => child.getAttribute("data-ui-key") === "k0")!;
        const initialBottom = layoutOf(host).at(-1);

        assert.equal(observed.has(host), true);
        assert.equal(observed.has(firstRow), true);
        assert.equal(initialBottom, "bottom 1600px");

        // Inline row disclosure expands `k0` from 40px to 240px: ResizeObserver triggers relayout and recomputes spacers.
        firstRow.rect = { left: 0, top: 0, width: 300, height: 240 };
        for (const callback of callbacks)
            callback([{ target: firstRow }]);
        for (const frame of frames.splice(0))
            frame();

        assert.notEqual(layoutOf(host).at(-1), initialBottom);

        // A wrapping `.ui-items-view--wrap` row wrapper is `display: contents`, so ResizeObserver observes its tile child (`firstElementChild`).
        const wrapHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
        const wrapRoot = FakeElement.of("ui-items-view ui-items-view--wrap", { "data-ui-id": "18" }).append(wrapHost);
        wrapHost.rect = { left: 0, top: 0, width: 300, height: 160 };
        page.append(wrapRoot);

        const wrapEngine = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
            root: page,
            metadata: { getItemValues: () => items, getItemsTemplateMetadata: () => undefined, getItemsFilterSortMetadata: () => undefined },
            templates: { getGroupTemplate: () => undefined, getEmptyTemplate: () => undefined },
            renderer: {
                getAncestorStack: () => [],
                renderItem: (_componentId: number, _item: unknown, key: string) => {
                    const tile = FakeElement.of("ui-card", { "data-ui-id": "19" });
                    tile.rect = { left: 0, top: 0, width: 140, height: 50 };
                    const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(tile);
                    row.rect = { left: 0, top: 0, width: 0, height: 0 };
                    return row;
                }
            },
            state: {},
            dom: { invalidate: () => undefined }
        }));

        wrapEngine.sync(real<Element>(wrapHost));

        const firstWrapRow = wrapHost.children.find(child => child.getAttribute("data-ui-key") === "k0")!;
        const firstWrapTile = firstWrapRow.children[0];
        const initialWrapBottom = layoutOf(wrapHost).at(-1);

        assert.equal(observed.has(firstWrapRow), false);
        assert.equal(observed.has(firstWrapTile), true);

        firstWrapTile.rect = { left: 0, top: 0, width: 140, height: 120 };
        for (const callback of callbacks)
            callback([{ target: firstWrapTile }]);
        for (const frame of frames.splice(0))
            frame();

        assert.notEqual(layoutOf(wrapHost).at(-1), initialWrapBottom);

        // Detach `wrapper`, notify ResizeObserver while detached (unobserving `host`), then reconnect and sync: `host` is observed again.
        wrapper.remove();
        for (const callback of callbacks)
            callback([{ target: host }]);
        assert.equal(observed.has(host), false);

        page.append(wrapper);
        engine.sync(real<Element>(host));
        assert.equal(observed.has(host), true);
    }
    finally {
        (globalThis as Record<string, unknown>).ResizeObserver = originalResizeObserver;
        window.requestAnimationFrame = originalRaf;
    }
});

test("remounting a previously expanded row re-measures its fresh height and table column or font changes invalidate off-screen cached heights", () => {
    const mutationCallbacks: ((records: { readonly target: unknown }[]) => void)[] = [];
    const fontListeners = new Map<string, Set<() => void>>();
    const originalMutationObserver = (globalThis as Record<string, unknown>).MutationObserver;
    const originalFonts = (fakeDocument as unknown as Record<string, unknown>).fonts;

    (globalThis as Record<string, unknown>).MutationObserver = class {
        private readonly callback: (records: { readonly target: unknown }[]) => void;

        public constructor(callback: (records: { readonly target: unknown }[]) => void) {
            this.callback = callback;
        }

        public observe(): void {
            mutationCallbacks.push(this.callback);
        }

        public disconnect(): void {
        }
    };
    (fakeDocument as unknown as Record<string, unknown>).fonts = {
        addEventListener: (type: string, listener: () => void) => {
            let set = fontListeners.get(type);
            if (set === undefined) {
                set = new Set();
                fontListeners.set(type, set);
            }
            set.add(listener);
        },
        removeEventListener: (type: string, listener: () => void) => {
            fontListeners.get(type)?.delete(listener);
        }
    };

    try {
        let rowHeight = 40;
        let expandedFirstMount = true;
        const items = Array.from({ length: 40 }, (_, index) => ({ key: `k${index}`, item: { Id: `k${index}` } }));
        const host = FakeElement.of("ui-table__host ui-items-view--stack ui-orientation--vertical", {
            "data-ui-items-host": "",
            "data-ui-host-mode": "virtualized"
        });
        const table = FakeElement.of("ui-table", { "data-ui-id": "27" }).append(FakeElement.of("ui-table__scroll").append(host));
        const page = FakeElement.of("page").append(table);

        host.rect = { left: 0, top: 0, width: 600, height: 160 };
        fakeDocument.body.replaceChildren(page);

        const engine = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
            root: real<ParentNode>(fakeDocument),
            metadata: { getItemValues: () => items, getItemsTemplateMetadata: () => undefined, getItemsFilterSortMetadata: () => undefined },
            templates: { getGroupTemplate: () => undefined, getEmptyTemplate: () => undefined },
            renderer: {
                getAncestorStack: () => [],
                renderItem: (_componentId: number, _item: unknown, key: string) => {
                    const row = FakeElement.of("ui-table__row", { "data-ui-key": key });
                    const height = key === "k0" && expandedFirstMount ? 200 : rowHeight;
                    row.rect = { left: 0, top: 0, width: 600, height };
                    return row;
                }
            },
            state: {},
            dom: { invalidate: () => undefined }
        }));

        engine.sync(real<Element>(host));

        // Scroll far down so `k0` unmounts while holding its 200px cached height, then remount `k0` at normal 40px height.
        expandedFirstMount = false;
        scrollTo(host, engine, 1000);
        assert.equal(host.children.some(child => child.getAttribute("data-ui-key") === "k0"), false);

        scrollTo(host, engine, 0);
        // All 40 rows are now 40px (`40 * 40 = 1600px`); rows 0..9 (10 rows = 400px) drawn, bottom spacer must be `30 * 40 = 1200px` (not polluted by stale 200px `k0`).
        assert.equal(layoutOf(host).at(-1), "bottom 1200px");

        // Narrowing a table column wraps text to 80px without changing `host.rect.width` (still 600px): table style mutation clears off-screen 40px cached heights.
        rowHeight = 80;
        for (const child of host.children) {
            if (child.hasAttribute("data-ui-key"))
                child.rect = { left: 0, top: 0, width: 600, height: 80 };
        }
        (table.style as unknown as CSSStyleDeclaration).setProperty("--ui-table-sized-columns", "120px 1fr");
        for (const callback of mutationCallbacks)
            callback([{ target: table }]);

        // Rows 0..7 (8 rows = 640px) drawn at 80px, remaining 32 off-screen rows re-estimated at 80px -> `32 * 80 = 2560px`!
        assert.equal(layoutOf(host).at(-1), "bottom 2560px");

        // Webfont `loadingdone` settles metrics to 50px without changing `host.rect.width`: cached heights invalidate and re-measure.
        rowHeight = 50;
        for (const child of host.children) {
            if (child.hasAttribute("data-ui-key"))
                child.rect = { left: 0, top: 0, width: 600, height: 50 };
        }
        for (const listener of fontListeners.get("loadingdone") ?? [])
            listener();

        // Rows 0..9 (10 rows = 500px) drawn at 50px, remaining 30 rows at 50px -> `30 * 50 = 1500px`.
        assert.equal(layoutOf(host).at(-1), "bottom 1500px");

        engine.dispose();
        assert.equal(fontListeners.get("loadingdone")?.size ?? 0, 0);
    }
    finally {
        (globalThis as Record<string, unknown>).MutationObserver = originalMutationObserver;
        (fakeDocument as unknown as Record<string, unknown>).fonts = originalFonts;
    }
});

test("detaching a virtualized table host unobserves its mounted rows and headers on ResizeObserver and disconnects tableTracks", () => {
    const originalResizeObserver = (globalThis as Record<string, unknown>).ResizeObserver;
    const originalMutationObserver = (globalThis as Record<string, unknown>).MutationObserver;
    const observed = new Set<unknown>();
    let tableMutationsConnected = 0;

    (globalThis as Record<string, unknown>).ResizeObserver = class {
        public observe(target: unknown): void {
            observed.add(target);
        }

        public unobserve(target: unknown): void {
            observed.delete(target);
        }

        public disconnect(): void {
            observed.clear();
        }
    };

    (globalThis as Record<string, unknown>).MutationObserver = class {
        public observe(): void {
            tableMutationsConnected++;
        }

        public disconnect(): void {
            tableMutationsConnected = 0;
        }
    };

    try {
        const items = [
            { key: "k0", item: { Group: "A" } },
            { key: "k1", item: { Group: "B" } }
        ];
        const table = FakeElement.of("ui-table", { "data-ui-id": "4" });
        const host = FakeElement.of("ui-table__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
        const scroll = FakeElement.of("ui-table__scroll").append(host);

        host.rect = { left: 0, top: 0, width: 500, height: 300 };
        scroll.rect = { left: 0, top: 0, width: 500, height: 300 };
        table.append(scroll);
        fakeDocument.body.replaceChildren(table);

        const engine = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
            root: real<ParentNode>(fakeDocument),
            metadata: {
                getItemValues: () => items,
                getItemsTemplateMetadata: () => undefined,
                getItemsFilterSortMetadata: () => undefined
            },
            templates: {
                getGroupTemplate: () => FakeElement.of("", {}, "template"),
                getEmptyTemplate: () => undefined
            },
            renderer: {
                getAncestorStack: () => [],
                renderFromTemplate: () => {
                    const header = FakeElement.of("ui-items-group");
                    header.rect = { left: 0, top: 0, width: 500, height: 28 };
                    return header;
                },
                renderItem: (_componentId: number, _item: unknown, key: string) => {
                    const row = FakeElement.of("ui-table__row", { "data-ui-key": key });
                    row.rect = { left: 0, top: 0, width: 500, height: 36 };
                    return row;
                }
            },
            state: {},
            dom: { invalidate: () => undefined }
        }));

        engine.sync(real<Element>(host));
        // 1 host + 2 rows + 2 group headers = 5 observed ResizeObserver targets, 1 table MutationObserver.
        assert.equal(observed.size, 5);
        assert.equal(tableMutationsConnected, 1);

        // Detaching the table and sweeping hosts releases the host, every mounted row, every group header, and tableTracks.
        table.remove();
        assert.deepEqual(engine.hosts(), []);
        assert.equal(observed.size, 0);
        assert.equal(tableMutationsConnected, 0);

        // Re-attaching and syncing re-observes the host, its rows, and its headers.
        fakeDocument.body.append(table);
        engine.sync(real<Element>(host));
        assert.equal(observed.size, 5);
        assert.equal(tableMutationsConnected, 1);

        engine.dispose();
    }
    finally {
        (globalThis as Record<string, unknown>).ResizeObserver = originalResizeObserver;
        (globalThis as Record<string, unknown>).MutationObserver = originalMutationObserver;
    }
});
