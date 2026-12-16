// Where the pinned columns stick: the first at the table's edge, each next one after the widths before it, and all past a start grip's track.

import assert from "node:assert/strict";
import test from "node:test";

import { pinOffsets, zeroTracks } from "../src/interactions/grid-tracks.ts";
import { FakeElement, installFakeDom, real } from "./fake-dom.ts";

installFakeDom();

const { leadsWithGrip } = await import("../src/interactions/table-columns-engine.ts");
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
