// A column's edge and its caption moved by the viewer: Escape mid-drag on the edge puts back the widths the drag found and keeps
// nothing, as a splitter's does; Alt with an arrow moves the column a place and says where it now stands.

import assert from "node:assert/strict";
import test, { mock } from "node:test";
import { FakeElement, FakeEvent, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

class FakePointerEvent extends FakeEvent {
    public readonly button = 0;
    public readonly pointerId = 1;
    public readonly clientX: number;
    public readonly clientY = 0;

    public constructor(type: string, clientX: number) {
        super(type);
        this.clientX = clientX;
    }
}

// The window's key listeners, a drag's among them, and what the browser was asked to keep.
const windowKeys: ((domEvent: FakeEvent) => void)[] = [];
const kept: string[] = [];

// A spoken line is taken away on the test's clock, which never runs: nothing waits on it.
mock.timers.enable({ apis: ["setTimeout"] });

installFakeDom({
    window: {
        addEventListener: (type: string, listener: (domEvent: FakeEvent) => void) => {
            if (type === "keydown")
                windowKeys.push(listener);
        },
        localStorage: {
            getItem: () => null,
            setItem: (key: string) => {
                kept.push(key);
            },
            removeItem: (key: string) => {
                kept.push(key);
            }
        }
    },
    PointerEvent: FakePointerEvent,
    MutationObserver: class {
        public observe(): void {
        }
    },
    // The three columns as laid out, whatever the widths written: a drag measures from the press, not from the last move.
    getComputedStyle: () => ({ gridTemplateColumns: "100px 100px 100px", overflowY: "visible", getPropertyValue: () => "" })
});

const { TableColumnsEngine } = await import("../src/interactions/table-columns-engine.ts");

const SizedVariable = "--ui-table-sized-columns";

/** A table of three 100-pixel columns on the page, the first caption's edge to drag. */
function table(): { root: FakeElement; edge: FakeElement } {
    const edge = FakeElement.of("ui-table__resizer", { "data-ui-table-column": "0" });
    const captions = [0, 1, 2].map(index => {
        const cell = FakeElement.of("ui-table__header-cell", { "data-ui-table-column": String(index), "data-ui-table-column-key": `c${index}` });
        const label = FakeElement.of("ui-table__caption", {}, "span");

        label.textContent = `Col ${index}`;
        label.rect = { left: index * 100 + 8, top: 8, width: 48, height: 18 };
        cell.rect = { left: index * 100, top: 0, width: 100, height: 36 };
        cell.append(label);
        return cell;
    });

    captions[0].append(edge);

    const root = FakeElement.of("ui-table", { "data-ui-name": "orders" })
        .append(FakeElement.of("ui-table__scroll").append(FakeElement.of("ui-table__header").append(...captions)));

    (root.style.setProperty as (name: string, value: string) => void)("--ui-table-columns", "100px 100px 100px");
    Object.assign(root.style, {
        *[Symbol.iterator]() {
            yield* Object.keys(root.style).filter(name => name.startsWith("--"));
        }
    });
    fakeDocument.body.replaceChildren(root);

    return { root, edge };
}

function sized(root: FakeElement): string {
    return (root.style.getPropertyValue as (name: string) => string)(SizedVariable);
}

test("Escape mid-drag puts back the widths the drag found and keeps nothing", () => {
    const { root, edge } = table();

    new TableColumnsEngine({ root: real<ParentNode>(root) });

    const found = sized(root);

    kept.length = 0;
    edge.dispatchEvent(new FakePointerEvent("pointerdown", 100));
    edge.dispatchEvent(new FakePointerEvent("pointermove", 140));
    assert.notEqual(sized(root), found, "the drag widened the column");

    const escape = new FakeKeyboardEvent("Escape");

    for (const listener of windowKeys)
        listener(escape);

    assert.equal(escape.defaultPrevented, true);
    assert.equal(sized(root), found);
    assert.deepEqual(kept, []);
});

test("Alt with an arrow on a caption moves its column a place, and a screen reader hears where it now stands", () => {
    const { root } = table();
    const captions = root.querySelectorAll(".ui-table__header-cell");

    root.classList.add("ui-table--reorderable");
    new TableColumnsEngine({ root: real<ParentNode>(root) });

    const moved = Object.assign(new FakeKeyboardEvent("ArrowRight", captions[0]), { altKey: true });

    captions[0].dispatchEvent(moved);

    assert.equal(moved.defaultPrevented, true);
    assert.equal((root.style.getPropertyValue as (name: string) => string)("--ui-table-order-0"), "1");
    assert.match(fakeDocument.body.querySelector(".ui-announcer[aria-live=\"polite\"]")?.children.at(-1)?.getAttribute("data-ui-words") ?? "", /"ui\.move\.done",\{"index":2,"count":3\}/);
});

test("pointer reorder waits for SwipeSlop before lifting a compact column caption pill, follows the pointer, and removes it on release", () => {
    const { root } = table();
    const captions = root.querySelectorAll(".ui-table__header-cell");

    root.classList.add("ui-table--reorderable");
    new TableColumnsEngine({ root: real<ParentNode>(root) });

    // A plain press (before SwipeSlop) neither dims the cell nor mounts a floating drag pill.
    captions[0].dispatchEvent(new FakePointerEvent("pointerdown", 30));
    captions[0].dispatchEvent(new FakePointerEvent("pointermove", 32));
    assert.equal(captions[0].hasAttribute("data-ui-table-dragging"), false);
    assert.equal(fakeDocument.body.querySelector(".ui-drag-picture"), null);

    // Crossing SwipeSlop lifts a compact `.ui-drag-picture` pill carrying the column caption and marks the drop edge.
    captions[0].dispatchEvent(new FakePointerEvent("pointermove", 180));
    assert.equal(captions[0].hasAttribute("data-ui-table-dragging"), true);

    const picture = fakeDocument.body.querySelector(".ui-drag-picture");
    assert.ok(picture !== null);
    assert.equal(picture.style.padding, "4px 8px");

    captions[0].dispatchEvent(new FakePointerEvent("pointerup", 180));
    assert.equal(captions[0].hasAttribute("data-ui-table-dragging"), false);
    assert.equal(fakeDocument.body.querySelector(".ui-drag-picture"), null);
    assert.equal((root.style.getPropertyValue as (name: string) => string)("--ui-table-order-0"), "1");
});

test("a sideways-scrolling table writes bare auto columns as minmax(max-content, auto) and resizes smoothly inside 32..120px", () => {
    const { root, edge } = table();

    root.classList.add("ui-scroll-x--auto");
    (root.style.setProperty as (name: string, value: string) => void)("--ui-table-columns", "auto 100px 100px");
    new TableColumnsEngine({ root: real<ParentNode>(fakeDocument.body) });

    assert.equal(sized(root), "minmax(max-content, auto) 100px 100px");

    edge.dispatchEvent(new FakePointerEvent("pointerdown", 100));
    edge.dispatchEvent(new FakePointerEvent("pointermove", 88));
    edge.dispatchEvent(new FakePointerEvent("pointerup", 88));

    assert.equal(sized(root), "88px 112px 100px");
});

test("removing a table from the DOM unobserves table, scroll and host on ResizeObserver without post-detach resize entries", () => {
    const originalResizeObserver = (globalThis as Record<string, unknown>).ResizeObserver;
    const originalMutationObserver = (globalThis as Record<string, unknown>).MutationObserver;
    const observed = new Set<unknown>();
    const mutationCallbacks: ((records: readonly unknown[]) => void)[] = [];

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
        private readonly callback: (records: readonly unknown[]) => void;

        public constructor(callback: (records: readonly unknown[]) => void) {
            this.callback = callback;
        }

        public observe(): void {
            mutationCallbacks.push(this.callback);
        }

        public disconnect(): void {
            const index = mutationCallbacks.indexOf(this.callback);
            if (index >= 0)
                mutationCallbacks.splice(index, 1);
        }

        public takeRecords(): unknown[] {
            return [];
        }
    };

    try {
        const { root } = table();
        const host = FakeElement.of("ui-table__host");
        root.querySelector(".ui-table__scroll")!.append(host);
        fakeDocument.body.replaceChildren(root);

        new TableColumnsEngine({ root: real<ParentNode>(fakeDocument.body) });
        assert.equal(observed.size, 3);

        root.remove();
        for (const callback of [...mutationCallbacks])
            callback([{ type: "childList", target: fakeDocument.body, addedNodes: [], removedNodes: [root] }]);

        assert.equal(observed.size, 0);
    }
    finally {
        (globalThis as Record<string, unknown>).ResizeObserver = originalResizeObserver;
        (globalThis as Record<string, unknown>).MutationObserver = originalMutationObserver;
    }
});
