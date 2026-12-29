// Items taken out of one list onto another component that takes their kind, by a drag or by Ctrl+X/Ctrl+C and Ctrl+V: what the drop
// carries, where it lands, what the drag allows and marks, and the refusals — a disabled source or target, the source's own rows, a
// drag that is not the page's items.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

class FakeDataTransfer {
    public effectAllowed = "";
    public dropEffect = "";
    public readonly types: string[] = [];

    public setData(type: string): void {
        if (!this.types.includes(type))
            this.types.push(type);
    }

    public setDragImage(): void {
        // The picture is the browser's: nothing here reads it.
    }
}

class FakeDragEvent extends FakeEvent {
    public readonly dataTransfer: FakeDataTransfer;
    public relatedTarget: FakeElement | null = null;
    public clientX = 0;
    public clientY = 0;

    public constructor(type: string, dataTransfer = new FakeDataTransfer()) {
        super(type);
        this.dataTransfer = dataTransfer;
    }
}

class FakePointerEvent extends FakeEvent {
    public readonly button = 0;
}

class FakeCustomEvent extends FakeEvent {
    public readonly detail: unknown;

    public constructor(type: string, init: { readonly detail?: unknown } = {}) {
        super(type);
        this.detail = init.detail ?? null;
    }
}

installFakeDom({ DragEvent: FakeDragEvent, PointerEvent: FakePointerEvent, CustomEvent: FakeCustomEvent });

const { ItemDragEngine } = await import("../src/interactions/item-drag-engine.ts");
const { ItemsReorderEngine, unmarkDraggedRow } = await import("../src/interactions/items-reorder-engine.ts");
const { allowedEffect, carriedRows, offeredItems } = await import("../src/interactions/item-drags.ts");

type List = { readonly root: FakeElement; readonly host: FakeElement; readonly rows: FakeElement[] };

/** A list keyed `id` of rows 10 pixels tall; a wrapping one's rows are `display: contents`, drawn by their tiles alone. */
function list(id: string, keys: readonly string[], attributes: Readonly<Record<string, string>> = {}, wrap = false): List {
    const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" });
    const root = FakeElement.of(wrap ? "ui-items-view ui-items-view--wrap" : "ui-items-view", { "data-ui-id": id, ...attributes }).append(host);
    const rows = keys.map((key, index) => {
        const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(FakeElement.of("ui-text", { "data-ui-id": `${id}-${key}` }));

        row.laidOut = !wrap;
        row.rect = { left: 0, top: index * 10, width: 100, height: 10 };

        return row;
    });

    host.append(...rows);

    return { root, host, rows };
}

/** A list offering its rows as cards and taking cards. */
const Cards = { "data-ui-drag-kind": "card", "data-ui-drag-effects": "move copy", "data-takes": "card" };

type Page = { readonly page: FakeElement; readonly drops: { readonly target: FakeElement; readonly detail: { readonly drop: Record<string, unknown>; readonly transfer: unknown } }[] };

/** The components on a page under both engines; every `drop:card` raised on it recorded with the component it was raised on. */
function page(...components: FakeElement[]): Page {
    const root = FakeElement.of("page").append(...components);
    const drops: Page["drops"][number][] = [];

    fakeDocument.body.replaceChildren(root);
    root.addEventListener("drop:card", domEvent => drops.push({ target: domEvent.target!, detail: (domEvent as unknown as FakeCustomEvent).detail as Page["drops"][number]["detail"] }));
    new ItemsReorderEngine({ root: real(root) });
    new ItemDragEngine({ root: real(root), targetOf: (element, kind) => element.closest<HTMLElement>(`[data-takes="${kind}"]`) });

    return { page: root, drops };
}

function chord(target: FakeElement, code: string): FakeKeyboardEvent {
    const domEvent = Object.assign(new FakeKeyboardEvent("", target), { code, ctrlKey: true, metaKey: false, altKey: false, shiftKey: false });

    target.dispatchEvent(domEvent);

    return domEvent;
}

function drag(type: string, target: FakeElement, dataTransfer: FakeDataTransfer, clientY = 0): FakeDragEvent {
    const domEvent = Object.assign(new FakeDragEvent(type, dataTransfer), { clientY });

    target.dispatchEvent(domEvent);

    return domEvent;
}

test("Ctrl+C in a wrapping list takes the cursor's tile, and Ctrl+V lands it at the end of a list with no cursor, after a chosen row", () => {
    const source = list("1", ["a", "b"], Cards, true);
    const target = list("2", ["x", "y"], Cards);
    const { drops } = page(source.root, target.root);

    source.rows[1].setAttribute("data-ui-row-focus", "");

    assert.equal(chord(source.root, "KeyC").defaultPrevented, true);
    assert.equal(chord(target.root, "KeyV").defaultPrevented, true);
    assert.deepEqual(drops[0].detail.drop, { kind: "card", source: null, keys: ["b"], index: 2, folder: null, effect: "copy" });
    assert.equal(drops[0].detail.transfer, null);

    // A copy may be pasted again.
    target.rows[0].setAttribute("data-ui-selected", "");
    chord(target.root, "KeyV");

    assert.equal(drops[1].detail.drop.index, 1);
});

test("Ctrl+X is the plain drag: a move into a list of its kind, its rows moved ahead, and a copy into a component of another kind", () => {
    const source = list("1", ["a", "b"], Cards);
    const target = list("2", ["x"], Cards);
    const field = FakeElement.of("ui-input", { "data-ui-id": "3", "data-takes": "card" });
    const { drops } = page(source.root, target.root, field);

    source.rows[0].setAttribute("data-ui-row-focus", "");

    chord(source.root, "KeyX");
    assert.equal(source.rows[0].classList.contains("ui-row--cut"), true);

    chord(target.root, "KeyV");
    assert.equal(drops[0].detail.drop.effect, "move");
    assert.notEqual(drops[0].detail.transfer, null);
    assert.equal(source.rows[0].classList.contains("ui-row--cut"), false);

    chord(source.root, "KeyX");
    chord(field, "KeyV");
    assert.equal(drops[1].target, field);
    assert.equal(drops[1].detail.drop.effect, "copy");
    assert.equal(drops[1].detail.transfer, null);
});

test("a disabled source gives nothing to Ctrl+C, and a disabled target takes no paste", () => {
    const source = list("1", ["a"], Cards);
    const target = list("2", ["x"], Cards);
    const { drops } = page(source.root, target.root);

    source.rows[0].setAttribute("data-ui-row-focus", "");
    source.root.classes.add("ui-disabled");

    assert.equal(chord(source.root, "KeyC").defaultPrevented, false);
    chord(target.root, "KeyV");

    source.root.classes.delete("ui-disabled");
    target.root.classes.add("ui-loading");
    chord(source.root, "KeyC");

    assert.equal(chord(target.root, "KeyV").defaultPrevented, false);
    assert.deepEqual(drops, []);
});

test("a paste in the source itself drops nothing on a component around it that takes the kind", () => {
    const source = list("1", ["a"], { "data-ui-drag-kind": "card", "data-ui-drag-effects": "copy" });
    const around = FakeElement.of("ui-container", { "data-ui-id": "9", "data-takes": "card" }).append(source.root);
    const { drops } = page(around);

    source.rows[0].setAttribute("data-ui-row-focus", "");
    chord(source.root, "KeyC");

    assert.equal(chord(source.root, "KeyV").defaultPrevented, false);
    assert.deepEqual(drops, []);
});

test("a chosen row the host refuses to lift stays behind when the chosen rows are taken", () => {
    const source = list("1", ["a", "b", "c"], Cards);

    for (const row of source.rows)
        row.setAttribute("data-ui-selected", "");

    source.rows[1].setAttribute("data-ui-undraggable", "");
    source.rows[2].classes.add("ui-disabled");

    assert.deepEqual(carriedRows(real(source.rows[0]), real(source.rows)), [source.rows[0]]);

    const items = offeredItems(real(source.root), real(source.host), carriedRows(real(source.rows[0]), real(source.rows)));

    assert.deepEqual(items?.keys, ["a"]);
});

test("a drag of rows that also move among themselves allows a move whatever the kind is offered for", () => {
    const copyOnly = offeredItems(real(FakeElement.of("ui-items-view", { "data-ui-drag-kind": "card", "data-ui-drag-effects": "copy" })), real(FakeElement.of("")), [real(FakeElement.of(""))]);

    assert.equal(allowedEffect(copyOnly, true), "copyMove");
    assert.equal(allowedEffect(copyOnly, false), "copy");
    assert.equal(allowedEffect(null, true), "move");

    const source = list("1", ["a", "b"], { "data-ui-rows-draggable": "", "data-ui-drag-kind": "card", "data-ui-drag-effects": "copy" });
    const dataTransfer = new FakeDataTransfer();

    page(source.root);
    source.rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", source.rows[0], dataTransfer);

    assert.equal(dataTransfer.effectAllowed, "copyMove");
    assert.equal(drag("dragover", source.rows[1], dataTransfer, 17).dataTransfer.dropEffect, "move");
});

test("a drag that only offers the rows keeps its lift until it ends, and takes its marks off as it does", () => {
    const source = list("1", ["a", "b"], Cards);
    const dataTransfer = new FakeDataTransfer();
    const [first] = source.rows;

    page(source.root);
    first.dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", first, dataTransfer);
    first.dispatchEvent(new FakePointerEvent("pointercancel"));

    assert.equal(real<{ draggable: boolean }>(first).draggable, true);
    assert.equal(first.classList.contains("ui-row--dragging"), true);

    drag("dragend", first, dataTransfer);

    assert.equal(real<{ draggable: boolean }>(first).draggable, false);
    assert.equal(first.classList.contains("ui-row--dragging"), false);
});

test("a drag over the source's own rows is no drop on the component around it; one over another list of the kind is", () => {
    const source = list("1", ["a", "b"], { "data-ui-rows-draggable": "", ...Cards });
    const around = FakeElement.of("ui-container", { "data-ui-id": "9", "data-takes": "card" }).append(source.root);
    const target = list("2", ["x"], Cards);
    const { drops } = page(around, target.root);
    const dataTransfer = new FakeDataTransfer();
    const moves: number[] = [];

    source.root.addEventListener("move", domEvent => moves.push((domEvent as unknown as FakeCustomEvent & { detail: { index: number } }).detail.index));
    source.rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", source.rows[0], dataTransfer);
    drag("dragover", source.rows[1], dataTransfer, 17);

    assert.equal(around.hasAttribute("data-ui-item-drop-over"), false);

    drag("drop", source.rows[1], dataTransfer, 17);

    assert.deepEqual(moves, [1]);
    assert.deepEqual(drops, []);

    source.rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", source.rows[0], dataTransfer);

    assert.equal(drag("dragover", target.rows[0], dataTransfer, 7).defaultPrevented, true);
    assert.equal(target.rows[0].getAttribute("data-ui-row-drop"), "after");
});

test("a drag from another list reads the rows of a long list it stands over once, and again after a scroll moved them", () => {
    const source = list("1", ["a"], Cards);
    const target = list("2", Array.from({ length: 200 }, (_, index) => `k${index}`), Cards);
    const dataTransfer = new FakeDataTransfer();
    const count = { reads: 0, searches: 0 };
    const queryAll = target.root.querySelectorAll.bind(target.root);

    target.root.querySelectorAll = (selector: string): FakeElement[] => {
        count.searches += selector.includes("data-ui-row-drop") ? 1 : 0;
        return queryAll(selector);
    };

    for (const row of target.rows) {
        const box = row.getBoundingClientRect.bind(row);

        row.getBoundingClientRect = (): DOMRect => {
            count.reads++;
            return box();
        };
    }

    page(source.root, target.root);
    source.rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", source.rows[0], dataTransfer);
    drag("dragover", target.host, dataTransfer, 507);
    count.reads = 0;
    count.searches = 0;

    // Staying on the same row and side touches neither boxes nor drop marks; moving to another row updates once from cached boxes.
    drag("dragover", target.host, dataTransfer, 508);
    assert.equal(count.reads, 0);
    assert.equal(count.searches, 0);

    drag("dragover", target.host, dataTransfer, 807);

    assert.equal(count.reads, 0);
    assert.equal(count.searches, 1);
    assert.equal(target.rows[80].getAttribute("data-ui-row-drop"), "after");

    count.reads = 0;
    target.host.dispatchEvent(new FakeEvent("scroll"));
    drag("dragover", target.host, dataTransfer, 107);

    assert.ok(count.reads >= target.rows.length, `${count.reads} boxes read`);
    assert.equal(target.rows[10].getAttribute("data-ui-row-drop"), "after");
});

test("a field taking the kind wears the drop's mark, and says it draws a box, which then wears the edge alone; the drop takes both off", () => {
    const source = list("1", ["a"], { "data-ui-rows-draggable": "", ...Cards });
    const box = FakeElement.of("ui-field-box", {}, "textarea");
    const field = FakeElement.of("ui-text-area", { "data-ui-id": "5", "data-takes": "card" }).append(box);
    const { drops } = page(source.root, field);
    const dataTransfer = new FakeDataTransfer();

    source.rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", source.rows[0], dataTransfer);
    drag("dragover", box, dataTransfer);

    assert.equal(field.getAttribute("data-ui-item-drop-over"), "");
    assert.equal(field.hasAttribute("data-ui-drop-boxed"), true);

    drag("drop", box, dataTransfer);

    assert.equal(drops.length, 1);
    assert.equal(field.hasAttribute("data-ui-item-drop-over"), false);
    assert.equal(field.hasAttribute("data-ui-drop-boxed"), false);
});

test("a drag that carries none of the page's items, a file from the desktop, is left alone though a drag of items never ended", () => {
    const source = list("1", ["a"], Cards);
    const target = list("2", ["x"], Cards);
    const dataTransfer = new FakeDataTransfer();

    page(source.root, target.root);
    source.rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", source.rows[0], dataTransfer);

    const file = new FakeDataTransfer();

    file.types.push("Files");

    assert.equal(drag("dragover", target.rows[0], file).defaultPrevented, false);
    assert.equal(drag("dragover", target.rows[0], dataTransfer).defaultPrevented, true);
});

test("a move dropped on another list takes the marks off before its row leaves the page, so the row put back is not faded and lifts again", () => {
    const source = list("1", ["a", "b"], Cards);
    const target = list("2", ["x"], Cards);
    const { page: root, drops } = page(source.root, target.root);
    const dataTransfer = new FakeDataTransfer();
    const [first] = source.rows;
    let fadedAsTaken: boolean | null = null;

    // The transfer ahead of the answer, as the pipeline makes it: the dragged row taken off the page as the drop is raised.
    root.addEventListener("drop:card", () => {
        fadedAsTaken = first.classList.contains("ui-row--dragging");
        first.remove();
    });

    first.dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", first, dataTransfer);
    drag("drop", target.rows[0], dataTransfer, 7);
    // Fired at a row no longer on the page, it reaches no engine.
    drag("dragend", first, dataTransfer);

    assert.equal(drops.length, 1);
    assert.equal(fadedAsTaken, false);
    assert.equal(real<{ draggable: boolean }>(first).draggable, false);

    // Refused: the row stands where it stood, and the next drag lifts and marks it as the first did.
    source.host.insertBefore(first, source.rows[1]);
    first.dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", first, dataTransfer);

    assert.equal(first.classList.contains("ui-row--dragging"), true);

    drag("dragend", first, dataTransfer);

    assert.equal(first.classList.contains("ui-row--dragging"), false);
    assert.equal(real<{ draggable: boolean }>(first).draggable, false);
});

test("a row put back off the page wears no drag mark, nor the tile a wrap draws it by", () => {
    const { rows } = list("1", ["a"], Cards, true);
    const [row] = rows;
    const [tile] = row.children;

    row.classList.add("ui-row--dragging");
    tile.classList.add("ui-row--dragging");
    row.remove();
    unmarkDraggedRow(real(row));

    assert.equal(row.classList.contains("ui-row--dragging"), false);
    assert.equal(tile.classList.contains("ui-row--dragging"), false);
});

test("Escape lets go of the rows taken and is spent on it; with nothing taken it is left to whatever comes after", () => {
    const source = list("1", ["a", "b"], Cards);

    page(source.root);
    source.rows[0].setAttribute("data-ui-row-focus", "");
    chord(source.root, "KeyX");

    const letGo = new FakeKeyboardEvent("Escape", source.root);

    source.root.dispatchEvent(letGo);
    assert.equal(letGo.defaultPrevented, true);

    const nothing = new FakeKeyboardEvent("Escape", source.root);

    source.root.dispatchEvent(nothing);
    assert.equal(nothing.defaultPrevented, false);
});

test("rows cut from a list the page has since redrawn away still paste by their keys, with none moved ahead, and Escape is not spent on them", () => {
    const source = list("1", ["a", "b"], Cards);
    const target = list("2", ["x"], Cards);
    const { drops } = page(source.root, target.root);

    source.rows[0].setAttribute("data-ui-row-focus", "");
    chord(source.root, "KeyX");
    source.root.remove();

    chord(target.root, "KeyV");
    assert.deepEqual(drops[0].detail.drop.keys, ["a"]);
    assert.equal(drops[0].detail.transfer, null);

    chord(target.root, "KeyC");

    const copied = new FakeKeyboardEvent("Escape", target.root);

    target.root.dispatchEvent(copied);
    assert.equal(copied.defaultPrevented, true, "a copy from a list on the page is still there to let go of");

    const second = list("3", ["c"], Cards);

    page(second.root, target.root);
    second.rows[0].setAttribute("data-ui-row-focus", "");
    chord(second.root, "KeyX");
    second.root.remove();

    const gone = new FakeKeyboardEvent("Escape", target.root);

    target.root.dispatchEvent(gone);
    assert.equal(gone.defaultPrevented, false);
});

test("data grids lift rows across grids from closed cells or grips while refusing checkbox, detail chevron and open editor cells", () => {
    function grid(id: string, keys: readonly string[], withGrip: boolean): { readonly root: FakeElement; readonly host: FakeElement; readonly rows: FakeElement[] } {
        const host = FakeElement.of("ui-table__host", { "data-ui-items-host": "" });
        const scroll = FakeElement.of("ui-table__scroll").append(host);
        const attributes: Record<string, string> = { "data-ui-id": id, "data-ui-drag-source": `grid-${id}`, ...Cards };

        if (withGrip)
            attributes["data-ui-rows-drag-handle"] = "";

        const root = FakeElement.of("ui-table ui-data-grid", attributes).append(scroll);
        const rows = keys.map((key, index) => {
            const detailCell = FakeElement.of("ui-table__cell ui-data-grid__cell--detail", { "data-ui-no-row-open": "", "data-ui-no-row-drag": "" });
            const selectCell = FakeElement.of("ui-table__cell ui-table__cell--select", { "data-ui-table-select": "", "data-ui-no-row-open": "", "data-ui-no-row-drag": "" });
            const dataCell = FakeElement.of("ui-table__cell ui-data-grid__cell--editable", { "data-ui-no-row-open": "" }).append(FakeElement.of("ui-data-grid-cell", {}, "span"));
            const openEditor = FakeElement.of("ui-table__cell ui-data-grid__editor", { "data-ui-owns-keys": "", "data-ui-no-row-drag": "" });
            const row = FakeElement.of("ui-table__row", { "data-ui-key": key }).append(detailCell, selectCell, dataCell, openEditor);

            if (withGrip) {
                const grip = FakeElement.of("ui-row__grip", {}, "span");

                grip.rect = { left: 0, top: index * 32, width: 20, height: 32 };
                row.append(grip);
            }

            row.rect = { left: 0, top: index * 32, width: 320, height: 32 };

            return row;
        });

        host.append(...rows);

        return { root, host, rows };
    }

    const source = grid("10", ["o-1", "o-2"], false);
    const gripped = grid("11", ["g-1"], true);
    const target = grid("12", ["t-1"], false);
    const { drops } = page(source.root, gripped.root, target.root);

    const [detailCell, selectCell, dataCell, openEditor] = source.rows[0].children;
    const realRow = real(source.rows[0]);

    detailCell.dispatchEvent(new FakePointerEvent("pointerdown"));
    assert.equal(Boolean(realRow.draggable), false);

    selectCell.dispatchEvent(new FakePointerEvent("pointerdown"));
    assert.equal(Boolean(realRow.draggable), false);

    openEditor.dispatchEvent(new FakePointerEvent("pointerdown"));
    assert.equal(Boolean(realRow.draggable), false);

    dataCell.dispatchEvent(new FakePointerEvent("pointerdown"));
    assert.equal(realRow.draggable, true);

    const transfer = new FakeDataTransfer();

    drag("dragstart", source.rows[0], transfer);
    drag("dragover", target.rows[0], transfer, 28);
    assert.equal(target.rows[0].getAttribute("data-ui-row-drop"), "after");

    drag("drop", target.rows[0], transfer, 28);
    assert.deepEqual(drops[0].detail.drop, { kind: "card", source: "grid-10", keys: ["o-1"], index: 1, folder: null, effect: "move" });
    assert.deepEqual(drops[0].detail.transfer, { source: real(source.host), target: real(target.host), keys: ["o-1"], index: 1 });

    // On a gripped drag-source grid without Draggable, only the grip lifts the row.
    const grippedRow = gripped.rows[0];
    const grippedDataCell = grippedRow.children[2];
    const grip = grippedRow.children[4];

    grippedDataCell.dispatchEvent(new FakePointerEvent("pointerdown"));
    assert.equal(Boolean(real(grippedRow).draggable), false);

    grip.dispatchEvent(new FakePointerEvent("pointerdown"));
    assert.equal(real(grippedRow).draggable, true);
});

test("Ctrl+V refuses a cut when the source host or row became disabled after Ctrl+X", () => {
    const sourceA = list("20", ["a", "b"], Cards);
    const targetA = list("21", ["x"], Cards);
    const sceneA = page(sourceA.root, targetA.root);

    sourceA.rows[0].setAttribute("data-ui-row-focus", "");
    assert.equal(chord(sourceA.root, "KeyX").defaultPrevented, true);

    sourceA.root.classes.add("ui-disabled");
    assert.equal(chord(targetA.root, "KeyV").defaultPrevented, false);
    assert.equal(sceneA.drops.length, 0);
    assert.equal(sourceA.rows[0].classes.has("ui-row-cut"), false);

    const sourceB = list("22", ["a", "b"], Cards);
    const targetB = list("23", ["x"], Cards);
    const sceneB = page(sourceB.root, targetB.root);

    sourceB.rows[0].setAttribute("data-ui-row-focus", "");
    assert.equal(chord(sourceB.root, "KeyX").defaultPrevented, true);

    sourceB.rows[0].setAttribute("data-ui-undraggable", "");
    assert.equal(chord(targetB.root, "KeyV").defaultPrevented, false);
    assert.equal(sceneB.drops.length, 0);
});
