// Where the pinned columns stick: the first at the table's edge, each next one after the widths before it, and all past a start grip's track.

import assert from "node:assert/strict";
import test from "node:test";

import { pinOffsets, zeroTracks } from "../src/interactions/grid-tracks.ts";
import { FakeElement, fakeDocument, fakeWindowGlobals, installFakeDom, real } from "./fake-dom.ts";

installFakeDom(fakeWindowGlobals);

const { TableColumnsEngine, leadsWithGrip } = await import("../src/interactions/table-columns-engine.ts");
const { pinTableColumns, readSidewaysEmptyViewport, writeSidewaysEmptyViewport } = await import("../src/interactions/table-column-layout.ts");

test("each pinned column starts where the widths before it end", () => {
    assert.deepEqual(pinOffsets([120, 200, 300, 300], 3), [0, 120, 320]);
});

test("a width the layout has not given yet counts as nothing", () => {
    assert.deepEqual(pinOffsets([120, Number.NaN], 3), [0, 120, 120]);
});

test("no pinned columns, no offsets", () => {
    assert.deepEqual(pinOffsets([120, 200], 0), []);
});

test("a hidden column keeps its track, at zero and unbounded", () => {
    assert.deepEqual(zeroTracks([{ kind: "px", value: 120 }, { kind: "auto", value: 0, min: 80 }, { kind: "star", value: 1 }], new Set([1])), [
        { kind: "px", value: 120 },
        { kind: "px", value: 0 },
        { kind: "star", value: 1 }
    ]);
});

test("a start grip's track leads the columns' only while the table's rows drag by grips: its width is no column's", () => {
    const table = FakeElement.of("ui-table ui-drag-handle--start", { "data-ui-rows-draggable": "", "data-ui-rows-drag-handle": "" });

    assert.equal(leadsWithGrip(real(table)), true);

    table.removeAttribute("data-ui-rows-drag-handle");
    assert.equal(leadsWithGrip(real(table)), false);

    table.setAttribute("data-ui-rows-drag-handle", "");
    table.className = "ui-table ui-drag-handle--end";
    assert.equal(leadsWithGrip(real(table)), false);

    const dragSourceGrid = FakeElement.of("ui-table ui-data-grid ui-drag-handle--start", { "data-ui-drag-kind": "order", "data-ui-rows-drag-handle": "" });

    assert.equal(leadsWithGrip(real(dragSourceGrid)), true);
});

test("pinned columns exceeding 56% of a narrow scroll viewport set data-ui-table-unpinned and clear it once widened", () => {
    const scroll = FakeElement.of("ui-table__scroll");
    const header = FakeElement.of("ui-table__header").append(
        FakeElement.of("ui-table__header-cell ui-table__header-cell--pinned"),
        FakeElement.of("ui-table__header-cell ui-table__header-cell--pinned"),
        FakeElement.of("ui-table__header-cell")
    );
    const table = FakeElement.of("ui-table ui-table--pinned").append(scroll.append(header));
    const previousComputedStyle = globalThis.getComputedStyle;

    try {
        Object.assign(globalThis, {
            getComputedStyle: () => ({ gridTemplateColumns: "120px 140px 200px" })
        });

        scroll.rect = { left: 0, top: 0, width: 360, height: 100 };
        pinTableColumns(real(table));
        assert.equal(table.hasAttribute("data-ui-table-unpinned"), true);
        assert.equal(table.classList.contains("ui-table--pinned"), false);
        assert.equal(scroll.style["--ui-table-pin-edge"], undefined);

        scroll.rect = { left: 0, top: 0, width: 640, height: 100 };
        pinTableColumns(real(table));
        assert.equal(table.hasAttribute("data-ui-table-unpinned"), false);
        assert.equal(table.classList.contains("ui-table--pinned"), true);
        assert.equal(table.style["--ui-table-pin-1"], "120px");
        assert.equal(scroll.style["--ui-table-pin-edge"], "260px");
    }
    finally {
        Object.assign(globalThis, { getComputedStyle: previousComputedStyle });
    }
});

test("sideways empty tables write the scrollport width onto [data-ui-empty-placeholder] and clear it when hidden or non-sideways", () => {
    const placeholder = FakeElement.of("", { "data-ui-empty-placeholder": "" });
    const host = FakeElement.of("ui-table__host").append(placeholder);
    const scroll = FakeElement.of("ui-table__scroll").append(host);
    const table = FakeElement.of("ui-table ui-scroll-x--auto").append(scroll);

    scroll.rect = { left: 0, top: 0, width: 420, height: 180 };
    writeSidewaysEmptyViewport(readSidewaysEmptyViewport(real(table), real(scroll)));
    assert.equal(placeholder.style["--ui-table-viewport-width"], "420px");

    scroll.rect = { left: 0, top: 0, width: 0, height: 0 };
    writeSidewaysEmptyViewport(readSidewaysEmptyViewport(real(table), real(scroll)));
    assert.equal(placeholder.style["--ui-table-viewport-width"], undefined);

    scroll.rect = { left: 0, top: 0, width: 640, height: 180 };
    writeSidewaysEmptyViewport(readSidewaysEmptyViewport(real(table), real(scroll)));
    assert.equal(placeholder.style["--ui-table-viewport-width"], "640px");

    table.className = "ui-table";
    writeSidewaysEmptyViewport(readSidewaysEmptyViewport(real(table), real(scroll)));
    assert.equal(placeholder.style["--ui-table-viewport-width"], undefined);

    placeholder.remove();
    assert.equal(readSidewaysEmptyViewport(real(table), real(scroll)), null);
});

test("TableColumnsEngine shares one batched ResizeObserver across tables without interleaved reflows and ignores .ui-table--pinned class self-writes", () => {
    const events: string[] = [];
    const resizeCallbacks: ((entries: { readonly target: FakeElement }[]) => void)[] = [];
    const mutationCallbacks: ((records: readonly MutationRecord[]) => void)[] = [];
    const savedResizeObserver = globalThis.ResizeObserver;
    const savedMutationObserver = globalThis.MutationObserver;
    const savedComputedStyle = globalThis.getComputedStyle;

    globalThis.ResizeObserver = class {
        public constructor(callback: (entries: { readonly target: FakeElement }[]) => void) {
            resizeCallbacks.push(callback);
        }

        public observe(): void {
        }

        public unobserve(): void {
        }

        public disconnect(): void {
        }
    } as unknown as typeof ResizeObserver;
    globalThis.MutationObserver = class {
        public constructor(callback: (records: readonly MutationRecord[]) => void) {
            mutationCallbacks.push(callback);
        }

        public observe(): void {
        }

        public disconnect(): void {
        }
    } as unknown as typeof MutationObserver;
    let currentColumns = "120px 140px";
    Object.assign(globalThis, {
        getComputedStyle: () => {
            events.push("read");
            return { gridTemplateColumns: currentColumns, overflowY: "auto" };
        }
    });

    try {
        const makeTable = (id: string): { readonly table: FakeElement; readonly scroll: FakeElement; readonly host: FakeElement } => {
            const header = FakeElement.of("ui-table__header", { role: "row" }).append(
                FakeElement.of("ui-table__header-cell ui-table__header-cell--pinned", { "data-ui-table-column": "0", "data-ui-table-column-key": "A" }),
                FakeElement.of("ui-table__header-cell ui-table__header-cell--pinned", { "data-ui-table-column": "1", "data-ui-table-column-key": "B" })
            );
            const host = FakeElement.of("ui-table__host", { "data-ui-items-host": "" });
            const scroll = FakeElement.of("ui-table__scroll").append(header, host);
            const table = FakeElement.of("ui-table ui-table--pinned", { "data-ui-id": id }).append(scroll);

            const tableStyle = table.style as unknown as CSSStyleDeclaration;
            tableStyle.setProperty("--ui-table-columns", "120px auto");
            scroll.rect = { left: 0, top: 0, width: 640, height: 200 };
            host.rect = { left: 0, top: 0, width: 640, height: 200 };
            Object.assign(host, { scrollHeight: 500 });

            const origSetProperty = tableStyle.setProperty.bind(tableStyle);
            tableStyle.setProperty = (name: string, value: string): void => {
                events.push(`write:${id}:${name}`);
                origSetProperty(name, value);
            };

            return { table, scroll, host };
        };

        const t1 = makeTable("1");
        const t2 = makeTable("2");
        const root = FakeElement.of("page").append(t1.table, t2.table);
        fakeDocument.body.replaceChildren(root);

        new TableColumnsEngine({ root: real<ParentNode>(root) });

        // Exactly one shared ResizeObserver instance across both tables (6 observed targets).
        assert.equal(resizeCallbacks.length, 1);

        events.length = 0;
        currentColumns = "160px 140px";
        resizeCallbacks[0]([
            { target: t1.table },
            { target: t1.scroll },
            { target: t1.host },
            { target: t2.table },
            { target: t2.scroll },
            { target: t2.host }
        ]);

        const firstWrite = events.findIndex(entry => entry.startsWith("write:"));
        const lastRead = events.lastIndexOf("read");
        assert.ok(firstWrite > lastRead && lastRead >= 0, `expected all reads before writes across batched tables, got: ${events.join(", ")}`);

        // Toggling `.ui-table--pinned` (as `writeTablePinLayout` does) must NOT retrigger `layoutTracks` / `pin`.
        events.length = 0;
        t1.table.classList.toggle("ui-table--pinned", false);
        for (const callback of mutationCallbacks)
            callback([real<MutationRecord>({ type: "attributes", attributeName: "class", target: t1.table })]);
        assert.deepEqual(events, []);

        // Toggling layout-affecting `.ui-scroll-x--auto` DOES re-run `layoutTracks` (`--ui-table-sized-columns`).
        t1.table.classList.add("ui-scroll-x--auto");
        for (const callback of mutationCallbacks)
            callback([real<MutationRecord>({ type: "attributes", attributeName: "class", target: t1.table })]);
        assert.equal(t1.table.style["--ui-table-sized-columns"], "120px minmax(max-content, auto)");

        // A transparent nested `.ui-table` inside an outer `.ui-table__cell` or `.ui-tree__node` unfences `--ui-row-wash` on that cell/node alone,
        // while an opaque card or opaque nested table keeps the fence intact.
        const nestedTransparent = makeTable("3");
        const outerCell = FakeElement.of("ui-table__cell").append(nestedTransparent.table);
        const outerRow = FakeElement.of("ui-table__row").append(outerCell);
        t1.host.append(outerRow);

        const nestedInOpaqueCard = makeTable("4");
        const opaqueCard = FakeElement.of("ui-card ui-surface--surface").append(nestedInOpaqueCard.table);
        const cardCell = FakeElement.of("ui-table__cell").append(opaqueCard);
        t1.host.append(FakeElement.of("ui-table__row").append(cardCell));

        const nestedInTree = makeTable("5");
        const treeSlot = FakeElement.of("ui-tree__node").append(nestedInTree.table);
        const treeRoot = FakeElement.of("ui-tree").append(FakeElement.of("ui-tree__host").append(FakeElement.of("ui-tree__row").append(treeSlot)));
        root.append(treeRoot);

        const nestedDirectInPinnedCell = makeTable("6");
        const pinnedCell = FakeElement.of("ui-table__cell ui-table__cell--pinned").append(nestedDirectInPinnedCell.table);
        t1.host.append(FakeElement.of("ui-table__row").append(pinnedCell));

        new TableColumnsEngine({ root: real<ParentNode>(root) });

        assert.equal(outerCell.style["--ui-row-wash"], "inherit");
        assert.equal(outerCell.style["--ui-row-cursor-wash"], "inherit");
        assert.equal(treeSlot.style["--ui-row-wash"], "inherit");
        assert.equal(pinnedCell.style["--ui-row-wash"], undefined);
        assert.equal(nestedDirectInPinnedCell.table.style["--ui-row-wash"], "inherit");
        assert.equal(nestedDirectInPinnedCell.table.style["--ui-row-cursor-wash"], "inherit");
        assert.equal(cardCell.style["--ui-row-wash"], undefined);
    }
    finally {
        globalThis.ResizeObserver = savedResizeObserver;
        globalThis.MutationObserver = savedMutationObserver;
        Object.assign(globalThis, { getComputedStyle: savedComputedStyle });
    }
});
