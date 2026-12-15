// Mobile gestures on Android/Chromium: one top-of-stack `CloseWatcher` closes the topmost sheet, popup, dialog, or drawer without
// grouping async server-opened layers; side drawers swipe toward their edge to close; dismissible toasts swipe horizontally; touch row
// reorder drags from `.ui-row__grip` immediately or after a hold on gripless hosts without a context menu; and `@media (pointer: coarse)`
// grows only `::after` hit areas while leaving visual control dimensions untouched.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, FakeEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

type MockWatcher = {
    destroyed: boolean;
    emitClose(): void;
    destroy(): void;
};

const liveWatchers: MockWatcher[] = [];
const timers: { id: number; callback: () => void }[] = [];
let nextTimerId = 1;

class FakePointerEvent extends FakeEvent {
    public readonly button = 0;
    public readonly isPrimary = true;
    public readonly pointerId: number;
    public readonly pointerType: string;
    public readonly clientX: number;
    public readonly clientY: number;
    public readonly timeStamp: number;

    public constructor(type: string, options: { clientX: number; clientY: number; pointerType?: string; pointerId?: number; timeStamp?: number }) {
        super(type);
        this.clientX = options.clientX;
        this.clientY = options.clientY;
        this.pointerType = options.pointerType ?? "touch";
        this.pointerId = options.pointerId ?? 1;
        this.timeStamp = options.timeStamp ?? 0;
    }
}

installFakeDom({
    window: {
        CloseWatcher: class implements MockWatcher {
            public destroyed = false;
            private readonly listeners: (() => void)[] = [];

            public constructor() {
                liveWatchers.push(this);
            }

            public addEventListener(_type: "close", listener: () => void): void {
                this.listeners.push(listener);
            }

            public emitClose(): void {
                for (const listener of this.listeners.splice(0))
                    listener();
            }

            public destroy(): void {
                this.destroyed = true;
                this.listeners.length = 0;
                const index = liveWatchers.indexOf(this);

                if (index >= 0)
                    liveWatchers.splice(index, 1);
            }
        },
        innerWidth: 390,
        innerHeight: 844,
        addEventListener: () => undefined,
        removeEventListener: () => undefined,
        setTimeout: (callback: () => void) => {
            const id = nextTimerId++;

            timers.push({ id, callback });

            return id;
        },
        clearTimeout: (id: number) => {
            const index = timers.findIndex(entry => entry.id === id);

            if (index >= 0)
                timers.splice(index, 1);
        },
        requestAnimationFrame: () => 0
    },
    CSS: { escape: (value: string) => value },
    requestAnimationFrame: () => 0,
    matchMedia: (query: string) => ({
        matches: query === "(pointer: coarse)" || query === "(hover: none)",
        addEventListener: () => undefined,
        removeEventListener: () => undefined
    }),
    PointerEvent: FakePointerEvent,
    CustomEvent: class extends FakeEvent {
        public readonly detail: unknown;

        public constructor(type: string, init?: { detail?: unknown }) {
            super(type);
            this.detail = init?.detail;
        }
    },
    Event: class extends FakeEvent {
        public constructor(type: string) {
            super(type);
        }
    },
    MutationObserver: class {
        public observe(): void {
        }

        public disconnect(): void {
        }
    },
    getComputedStyle: () => ({
        length: 0,
        rowGap: "8px",
        height: "48px",
        paddingTop: "12px",
        paddingBottom: "12px",
        borderTopWidth: "1px",
        borderBottomWidth: "1px",
        transform: "none",
        filter: "none",
        perspective: "none",
        getPropertyValue: () => ""
    })
});

const { BackRankDialog, BackRankDrawer, BackRankSheet, pushBackLayer } = await import("../src/interactions/back-watcher.ts");
const { SideDrawerEngine } = await import("../src/interactions/side-drawer-engine.ts");
const { NotificationEngine } = await import("../src/interactions/notification-engine.ts");
const { ItemsReorderEngine } = await import("../src/interactions/items-reorder-engine.ts");

function triggerAndroidBack(): void {
    assert.equal(liveWatchers.length, 1, "expected exactly one active CloseWatcher");
    const watcher = liveWatchers.shift()!;

    watcher.emitClose();
}

test("CloseWatcher keeps at most one native watcher active and closes sheet -> dialog -> drawer one step per Android Back", () => {
    liveWatchers.length = 0;

    const closed: string[] = [];
    const popDrawer = pushBackLayer(BackRankDrawer, () => closed.push("drawer"));
    const popDialog = pushBackLayer(BackRankDialog, () => closed.push("dialog"));
    const popSheetParent = pushBackLayer(BackRankSheet, () => closed.push("sheet-parent"));
    const popSheetNested = pushBackLayer(BackRankSheet, () => closed.push("sheet-nested"));

    assert.equal(liveWatchers.length, 1);

    triggerAndroidBack();
    assert.deepEqual(closed, ["sheet-nested"]);
    assert.equal(liveWatchers.length, 1);

    triggerAndroidBack();
    assert.deepEqual(closed, ["sheet-nested", "sheet-parent"]);
    assert.equal(liveWatchers.length, 1);

    triggerAndroidBack();
    assert.deepEqual(closed, ["sheet-nested", "sheet-parent", "dialog"]);
    assert.equal(liveWatchers.length, 1);

    triggerAndroidBack();
    assert.deepEqual(closed, ["sheet-nested", "sheet-parent", "dialog", "drawer"]);
    assert.equal(liveWatchers.length, 0);

    popDrawer();
    popDialog();
    popSheetParent();
    popSheetNested();
});

test("mobile side drawer swipes toward its edge to close and springs back on a short touch drag", () => {
    liveWatchers.length = 0;

    const toggle = FakeElement.of("ui-shell__drawer-toggle", { "data-ui-drawer-toggle": "left-side" }, "button");
    const drawer = FakeElement.of("", { "data-ui-region": "left-side" });
    const shell = FakeElement.of("", { "data-ui-root": "", "data-ui-side-drawers": "md" }).append(toggle, drawer);

    drawer.rect = { left: 0, top: 0, width: 300, height: 844 };
    fakeDocument.body.replaceChildren(shell);

    new SideDrawerEngine({ root: real<ParentNode>(shell) });

    toggle.click();
    assert.equal(shell.getAttribute("data-ui-drawer-open"), "left-side");

    // Short leftward drag (40 px < 100 px threshold, slow): springs back, stays open.
    drawer.dispatchEvent(new FakePointerEvent("pointerdown", { clientX: 220, clientY: 200, timeStamp: 0 }));
    drawer.dispatchEvent(new FakePointerEvent("pointermove", { clientX: 180, clientY: 202, timeStamp: 100 }));
    assert.equal(drawer.style.transform, "translateX(-40px)");
    drawer.dispatchEvent(new FakePointerEvent("pointerup", { clientX: 180, clientY: 202, timeStamp: 250 }));
    assert.equal(shell.getAttribute("data-ui-drawer-open"), "left-side");

    // Full leftward swipe (140 px > 100 px threshold): closes the drawer.
    drawer.dispatchEvent(new FakePointerEvent("pointerdown", { clientX: 240, clientY: 200, timeStamp: 300 }));
    drawer.dispatchEvent(new FakePointerEvent("pointermove", { clientX: 100, clientY: 202, timeStamp: 380 }));
    drawer.dispatchEvent(new FakePointerEvent("pointerup", { clientX: 100, clientY: 202, timeStamp: 420 }));
    assert.equal(shell.hasAttribute("data-ui-drawer-open"), false);
});

test("dismissible toast swipes horizontally to dismiss while sticky connection notice refuses swipe", () => {
    fakeDocument.body.replaceChildren();
    Object.assign(fakeDocument, { visibilityState: "visible" });

    const engine = new NotificationEngine({ root: real<ParentNode>(fakeDocument.body) });
    const toast = real<FakeElement>(engine.show({ message: "Saved" }));

    toast.rect = { left: 16, top: 760, width: 358, height: 48 };

    toast.dispatchEvent(new FakePointerEvent("pointerdown", { clientX: 100, clientY: 780, timeStamp: 0 }));
    toast.dispatchEvent(new FakePointerEvent("pointermove", { clientX: 260, clientY: 782, timeStamp: 80 }));
    toast.dispatchEvent(new FakePointerEvent("pointerup", { clientX: 260, clientY: 782, timeStamp: 100 }));

    assert.equal(toast.classList.contains("ui-notification--leaving"), true);

    const stickyConnection = real<FakeElement>(engine.show({ message: "Reconnecting", connection: true, sticky: true }));

    stickyConnection.rect = { left: 16, top: 760, width: 358, height: 48 };
    stickyConnection.dispatchEvent(new FakePointerEvent("pointerdown", { clientX: 100, clientY: 780, timeStamp: 0 }));
    stickyConnection.dispatchEvent(new FakePointerEvent("pointermove", { clientX: 280, clientY: 782, timeStamp: 80 }));
    stickyConnection.dispatchEvent(new FakePointerEvent("pointerup", { clientX: 280, clientY: 782, timeStamp: 100 }));

    assert.equal(stickyConnection.classList.contains("ui-notification--leaving"), false);
});

test("touch row reorder moves immediately from `.ui-row__grip` and cancels cleanly on pointercancel", () => {
    const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" });
    const root = FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", {
        "data-ui-id": "12",
        "data-ui-rows-draggable": "",
        "data-ui-rows-drag-handle": ""
    }).append(host);

    const rows = [0, 1, 2].map(index => {
        const grip = FakeElement.of("ui-row__grip");
        const row = FakeElement.of("ui-items-view__item", { "data-ui-key": `r${index}` }).append(grip);

        grip.rect = { left: 8, top: index * 44 + 12, width: 20, height: 20 };
        row.rect = { left: 0, top: index * 44, width: 320, height: 44 };
        host.append(row);

        return { row, grip };
    });

    fakeDocument.body.replaceChildren(root);

    const moves: { key: string; index: number }[] = [];

    root.addEventListener("move", domEvent => {
        const target = domEvent.target;
        const detail = (domEvent as unknown as { detail?: { index?: number } }).detail;

        if (target !== null && typeof detail?.index === "number")
            moves.push({ key: target.getAttribute("data-ui-key") ?? "", index: detail.index });
    });

    new ItemsReorderEngine({ root: real<ParentNode>(root) });

    // Drag row r0's grip below row r2's midpoint and release on r2: raises move to index 2.
    rows[0].grip.dispatchEvent(new FakePointerEvent("pointerdown", { clientX: 16, clientY: 20 }));
    rows[2].row.dispatchEvent(new FakePointerEvent("pointermove", { clientX: 16, clientY: 120 }));
    assert.equal(rows[0].row.classList.contains("ui-row--dragging"), true);
    assert.equal(rows[2].row.getAttribute("data-ui-row-drop"), "after");
    // The preview floats 32 px above clientY=120 (120 - 44 - 32 = 44) while drop hit-testing remains anchored at clientY=120.
    assert.equal(fakeDocument.body.querySelector(".ui-drag-picture")?.style.transform, "translate(4px, 44px)");

    rows[2].row.dispatchEvent(new FakePointerEvent("pointerup", { clientX: 16, clientY: 120 }));
    assert.deepEqual(moves, [{ key: "r0", index: 2 }]);
    assert.equal(rows[0].row.classList.contains("ui-row--dragging"), false);

    // Drag interrupted by pointercancel: cleans up marks and raises no move.
    rows[1].grip.dispatchEvent(new FakePointerEvent("pointerdown", { clientX: 16, clientY: 64 }));
    rows[2].row.dispatchEvent(new FakePointerEvent("pointermove", { clientX: 16, clientY: 120 }));
    rows[2].row.dispatchEvent(new FakePointerEvent("pointercancel", { clientX: 16, clientY: 120 }));
    assert.deepEqual(moves, [{ key: "r0", index: 2 }]);
    assert.equal(rows[1].row.classList.contains("ui-row--dragging"), false);
});

test("coarse pointer styles expand only `::after` hit areas without altering visual control heights", async () => {
    const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
    const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

    assert.match(css, /@media \(pointer: coarse\) \{[\s\S]*?\.ui-checkbox:not\(/);
    assert.match(css, /@media \(pointer: coarse\) \{[\s\S]*?\.ui-table__resizer::after \{/);
    assert.match(css, /@media \(pointer: coarse\) \{[\s\S]*?\.ui-grid-splitter\.ui-orientation--vertical::after \{/);
    assert.doesNotMatch(css, /@media \(pointer: coarse\) \{[^}]*\b(?:min-height|height|width):\s*\d/);
});
