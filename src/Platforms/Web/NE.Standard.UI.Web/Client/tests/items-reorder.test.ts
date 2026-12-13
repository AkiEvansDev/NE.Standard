// A row of an items view or a table put in another place by the reader: the index it takes, what a drop between two rows and
// Alt with an arrow raises, the offset a windowed host adds, and the refusals — a row that may not move, a host whose rows do not, a
// sort that would put the row back, a place in another group — and the row standing in its new place until the command's answer. A
// drag over a long list reads its rows once, and again only after they change or scroll, or a spacer standing for undrawn rows resizes.

import assert from "node:assert/strict";
import test, { mock } from "node:test";
import { FakeElement, FakeEvent, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

class FakeDragEvent extends FakeEvent {
    public readonly dataTransfer = {
        effectAllowed: "",
        dropEffect: "",
        image: null as { readonly element: unknown; readonly x: number; readonly y: number } | null,
        setData: (): void => undefined,
        setDragImage(element: unknown, x: number, y: number): void {
            this.image = { element, x, y };
        }
    };
    public relatedTarget: FakeElement | null = null;
    public clientX = 0;
    public clientY = 0;
}

class FakePointerEvent extends FakeEvent {
    public readonly button = 0;
}

/** A row's `move`, which the fake DOM aims at the row it is raised on, as it does its own events. */
class FakeCustomEvent extends FakeEvent {
    public readonly detail: unknown;

    public constructor(type: string, init: { readonly detail?: unknown } = {}) {
        super(type);
        this.detail = init.detail ?? null;
    }
}

// A spoken line is taken away on the test's clock, which never runs: nothing waits on it.
mock.timers.enable({ apis: ["setTimeout"] });

/** A change the browser reports: rows put in or taken out, or an attribute of the element written. */
type FakeRecord = { readonly type: "childList" | "attributes"; readonly target: FakeElement; readonly attributeName?: string };

// The observers the engine makes, so a test can tell them of a change the browser would report.
const observers: FakeMutationObserver[] = [];

class FakeMutationObserver {
    private readonly callback: (records: readonly FakeRecord[]) => void;
    private observed: { readonly target: FakeElement; readonly attributeFilter: readonly string[] } | null = null;

    public constructor(callback: (records: readonly FakeRecord[]) => void) {
        this.callback = callback;
        observers.push(this);
    }

    public observe(target: FakeElement, options: { readonly attributeFilter?: readonly string[] }): void {
        this.observed = { target, attributeFilter: options.attributeFilter ?? [] };
    }

    public disconnect(): void {
        this.observed = null;
    }

    /** Hears the change as the browser would: in what it observes, an attribute only where its filter names it. */
    public report(record: FakeRecord): void {
        if (this.observed === null || !this.observed.target.contains(record.target))
            return;

        if (record.type === "attributes" && !this.observed.attributeFilter.includes(record.attributeName ?? ""))
            return;

        this.callback([record]);
    }
}

function report(record: FakeRecord): void {
    for (const observer of observers)
        observer.report(record);
}

installFakeDom({ DragEvent: FakeDragEvent, PointerEvent: FakePointerEvent, CustomEvent: FakeCustomEvent, MutationObserver: FakeMutationObserver, getComputedStyle: () => ({ direction: "ltr" }) });

const { ItemsReorderEngine, itemMoveEvent, movedIndex } = await import("../src/interactions/items-reorder-engine.ts");
const { PendingMoves } = await import("../src/state/pending-moves.ts");
const { RowGripDecorator } = await import("../src/items/row-grip.ts");

test("a row put beside another takes the index the collection's Move puts it at, and none where it would not move", () => {
    const order = ["a", "b", "c", "d"];

    assert.equal(movedIndex(order, "a", "c", "after"), 2);
    assert.equal(movedIndex(order, "d", "b", "before"), 1);
    assert.equal(movedIndex(order, "a", "d", "after"), 3);
    assert.equal(movedIndex(order, "c", "a", "before"), 0);
    assert.equal(movedIndex(order, "b", "c", "before"), null);
    assert.equal(movedIndex(order, "b", "a", "after"), null);
    assert.equal(movedIndex(order, "b", "b", "after"), null);
    assert.equal(movedIndex(order, "x", "a", "before"), null);
});

type List = { readonly root: FakeElement; readonly host: FakeElement; readonly rows: FakeElement[]; readonly moves: number[] };

/**
 * An items view whose rows a, b and c stand 10 pixels tall each, its rows draggable, the keyboard's cursor on b; each row in the group
 * `groups` names at its place, where it names one.
 */
function list(hostAttributes: Readonly<Record<string, string>> = {}, groups: readonly (string | null)[] = []): List {
    const host = FakeElement.of("", { "data-ui-items-host": "", ...hostAttributes });
    const root = FakeElement.of("ui-items-view", { "data-ui-id": "5", "data-ui-rows-draggable": "" }).append(host);
    const rows = ["a", "b", "c"].map((key, index) => {
        const group = groups[index] ?? null;
        const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key, ...(group === null ? {} : { "data-ui-group": group }) })
            .append(FakeElement.of("ui-text", { "data-ui-id": "6" }));

        row.rect = { left: 0, top: index * 10, width: 100, height: 10 };

        return row;
    });
    const moves: number[] = [];

    host.append(...rows);
    rows[1].setAttribute("data-ui-row-focus", "");
    fakeDocument.body.replaceChildren(root);
    root.addEventListener("move", domEvent => moves.push((domEvent as unknown as CustomEvent<{ index: number }>).detail.index));

    return { root, host, rows, moves };
}

function altKey(target: FakeElement, key: string): FakeKeyboardEvent {
    const domEvent = Object.assign(new FakeKeyboardEvent(key, target), { altKey: true, ctrlKey: false, metaKey: false, shiftKey: false });

    target.dispatchEvent(domEvent);

    return domEvent;
}

/** The words the page's polite live region said last, as their mark carries them. */
function lastSaid(): string {
    return fakeDocument.body.querySelector(".ui-announcer[aria-live=\"polite\"]")?.children.at(-1)?.getAttribute("data-ui-words") ?? "";
}

test("Alt+Down and Alt+Up move the keyboard's row one place past its neighbour, and take the keys at an end", () => {
    const view = list();

    new ItemsReorderEngine({ root: real(view.root) });

    assert.equal(altKey(view.root, "ArrowDown").defaultPrevented, true);
    assert.match(lastSaid(), /"ui\.move\.done",\{"index":3,"count":3\}/, "a screen reader hears where the row now stands");
    assert.equal(altKey(view.root, "ArrowUp").defaultPrevented, true);
    assert.deepEqual(view.moves, [2, 0]);

    view.rows[1].removeAttribute("data-ui-row-focus");
    view.rows[0].setAttribute("data-ui-row-focus", "");

    assert.equal(altKey(view.root, "ArrowUp").defaultPrevented, true);
    assert.deepEqual(view.moves, [2, 0]);
});

test("across a horizontal list Alt+Left and Alt+Right move the row a place; down a list they are the browser's Back and Forward", () => {
    const down = list();

    new ItemsReorderEngine({ root: real(down.root) });

    assert.equal(altKey(down.root, "ArrowRight").defaultPrevented, false);
    assert.deepEqual(down.moves, []);

    const across = list();

    across.root.classList.add("ui-orientation--horizontal");
    across.rows.forEach((row, index) => {
        row.rect = { left: index * 10, top: 0, width: 10, height: 10 };
    });
    new ItemsReorderEngine({ root: real(across.root) });

    assert.equal(altKey(across.root, "ArrowRight").defaultPrevented, true);
    altKey(across.root, "ArrowLeft");

    assert.deepEqual(across.moves, [2, 0]);
});

test("in a wrap Alt+Down and Alt+Up move the row a line, to the place under or over it, and Alt+Right a place", () => {
    const host = FakeElement.of("", { "data-ui-items-host": "" });
    const root = FakeElement.of("ui-items-view ui-items-view--wrap", { "data-ui-id": "5", "data-ui-rows-draggable": "" }).append(host);
    // Two lines of three tiles: a b c over d e f.
    const rows = ["a", "b", "c", "d", "e", "f"].map((key, index) => {
        const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(FakeElement.of("ui-text", { "data-ui-id": "6" }));

        row.rect = { left: (index % 3) * 10, top: Math.floor(index / 3) * 10, width: 10, height: 10 };

        return row;
    });
    const moves: number[] = [];

    host.append(...rows);
    rows[1].setAttribute("data-ui-row-focus", "");
    fakeDocument.body.replaceChildren(root);
    root.addEventListener("move", domEvent => moves.push((domEvent as unknown as CustomEvent<{ index: number }>).detail.index));
    new ItemsReorderEngine({ root: real(root) });

    // b under e: after e in the order without b.
    altKey(root, "ArrowDown");
    rows[1].removeAttribute("data-ui-row-focus");
    rows[4].setAttribute("data-ui-row-focus", "");
    // e over b: before b in the order without e.
    altKey(root, "ArrowUp");
    altKey(root, "ArrowRight");

    assert.deepEqual(moves, [4, 1, 5]);
});

test("a windowed host's row takes its place in the whole query, the window's offset added", () => {
    const view = list({ "data-ui-host-mode": "windowed", "data-ui-window-offset": "40" });

    view.host.setAttribute("data-ui-window-total", "90");
    new ItemsReorderEngine({ root: real(view.root) });
    altKey(view.root, "ArrowUp");

    assert.deepEqual(view.moves, [40]);
    assert.match(lastSaid(), /"index":41,"count":90/, "counted in the whole query");
});

test("a row that may not move, a host whose rows do not and a sorted host leave Alt and an arrow alone", () => {
    const refused = list();

    refused.rows[1].setAttribute("data-ui-undraggable", "");
    new ItemsReorderEngine({ root: real(refused.root) });

    assert.equal(altKey(refused.root, "ArrowDown").defaultPrevented, false);

    const still = list();

    still.root.removeAttribute("data-ui-rows-draggable");
    new ItemsReorderEngine({ root: real(still.root) });

    assert.equal(altKey(still.root, "ArrowDown").defaultPrevented, false);

    const sorted = list();
    const services = { metadata: { getItemsFilterSortMetadata: () => undefined }, state: {}, keysOf: () => null };

    sorted.root.append(FakeElement.of("", { "data-ui-items-query": JSON.stringify({ filters: [], sorts: [{ itemProperty: "Title", direction: "Ascending" }] }) }));
    new ItemsReorderEngine({ root: real(sorted.root), services: real(services) });

    assert.equal(altKey(sorted.root, "ArrowDown").defaultPrevented, false);
    assert.deepEqual([...refused.moves, ...still.moves, ...sorted.moves], []);
});

function drag(type: string, target: FakeElement, clientY = 0): FakeDragEvent {
    const domEvent = Object.assign(new FakeDragEvent(type), { clientY });

    target.dispatchEvent(domEvent);

    return domEvent;
}

test("a row dropped on the lower half of another lands after it, marked there while it is over it", () => {
    const view = list();

    new ItemsReorderEngine({ root: real(view.root) });

    const [first, , third] = view.rows;

    first.dispatchEvent(new FakePointerEvent("pointerdown"));
    assert.equal(real<{ draggable: boolean }>(first).draggable, true);

    drag("dragstart", first);
    assert.equal(drag("dragover", third, 27).defaultPrevented, true);
    assert.equal(third.getAttribute("data-ui-row-drop"), "after");

    drag("drop", third, 27);

    assert.deepEqual(view.moves, [2]);
    assert.equal(third.hasAttribute("data-ui-row-drop"), false);
    assert.equal(real<{ draggable: boolean }>(first).draggable, false);
});

test("a dragged row's picture is held where the press took it, measured from the row's own box", () => {
    const view = list();

    new ItemsReorderEngine({ root: real(view.root) });

    const [first] = view.rows;

    first.rect = { left: 20, top: 100, width: 500, height: 28 };
    first.dispatchEvent(new FakePointerEvent("pointerdown"));

    const start = Object.assign(new FakeDragEvent("dragstart"), { clientX: 50, clientY: 110 });

    first.dispatchEvent(start);

    assert.deepEqual(start.dataTransfer.image, { element: first, x: 30, y: 10 });
});

test("a press that lifts a row takes away a selection the reader left across rows, which the browser would drag instead", () => {
    const view = list();

    new ItemsReorderEngine({ root: real(view.root) });
    fakeDocument.selection.isCollapsed = false;

    view.rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));

    assert.equal(fakeDocument.selection.isCollapsed, true);
    assert.equal(real<{ draggable: boolean }>(view.rows[0]).draggable, true);
});

test("a press the browser cancels gives the row back its own state; one cancelled by the drag it started keeps it lifted", () => {
    const view = list();

    new ItemsReorderEngine({ root: real(view.root) });

    const [first, , third] = view.rows;

    first.dispatchEvent(new FakePointerEvent("pointerdown"));
    first.dispatchEvent(new FakePointerEvent("pointercancel"));
    assert.equal(real<{ draggable: boolean }>(first).draggable, false);

    first.dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", first);
    first.dispatchEvent(new FakePointerEvent("pointercancel"));
    assert.equal(real<{ draggable: boolean }>(first).draggable, true);

    drag("drop", third, 27);
    assert.equal(real<{ draggable: boolean }>(first).draggable, false);
});

test("a grouped view's row moves within its group: Alt at the group's edge does nothing and another group's row is no place", () => {
    // Drawn as the group renderer draws them: a and b under the first header, c under the second.
    const view = list({}, ["first", "first", "second"]);

    view.host.replaceChildren(FakeElement.of("", { "data-ui-group-header": "" }), view.rows[0], view.rows[1], FakeElement.of("", { "data-ui-group-header": "" }), view.rows[2]);
    new ItemsReorderEngine({ root: real(view.root) });

    assert.equal(altKey(view.root, "ArrowDown").defaultPrevented, true);
    assert.deepEqual(view.moves, []);

    altKey(view.root, "ArrowUp");
    assert.deepEqual(view.moves, [0]);

    const [first, , third] = view.rows;

    first.dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", first);
    drag("dragover", third, 27);
    assert.equal(third.hasAttribute("data-ui-row-drop"), false);

    drag("drop", third, 27);
    assert.deepEqual(view.moves, [0]);
});

test("a group's header is no place to land, though the room past a list's last row is", () => {
    const view = list({}, ["first", "second", "second"]);
    const header = FakeElement.of("", { "data-ui-group-header": "" });

    view.host.replaceChildren(FakeElement.of("", { "data-ui-group-header": "" }), view.rows[0], header, view.rows[1], view.rows[2]);
    new ItemsReorderEngine({ root: real(view.root) });

    view.rows[1].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", view.rows[1]);
    drag("dragover", header);
    assert.deepEqual(view.rows.map(row => row.hasAttribute("data-ui-row-drop")), [false, false, false]);

    drag("dragover", view.host, 35);
    assert.equal(view.rows[2].getAttribute("data-ui-row-drop"), "after");
});

test("the gap between two rows is the place between them, never the list's end", () => {
    const view = list();

    // A stack's spacing: four pixels between the rows, which the host itself stands under.
    view.rows.forEach((row, index) => {
        row.rect = { left: 0, top: index * 14, width: 100, height: 10 };
    });
    new ItemsReorderEngine({ root: real(view.root) });

    const [first, second, third] = view.rows;

    first.dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", first);

    // Beside the dragged row, a drop would leave it where it is: no line, and none at the end of the list.
    assert.equal(drag("dragover", view.host, 12).defaultPrevented, true);
    assert.deepEqual(view.rows.map(row => row.hasAttribute("data-ui-row-drop")), [false, false, false]);

    drag("dragover", view.host, 26);
    assert.equal(second.getAttribute("data-ui-row-drop"), "after");
    assert.equal(third.hasAttribute("data-ui-row-drop"), false);

    drag("drop", view.host, 26);
    assert.deepEqual(view.moves, [1]);
});

test("between two rows the line has one place, in the middle of the gap, whichever of them or the gap the pointer is over", () => {
    const view = list();

    view.rows.forEach((row, index) => {
        row.rect = { left: 0, top: index * 14, width: 100, height: 10 };
    });
    new ItemsReorderEngine({ root: real(view.root) });

    const [first, second, third] = view.rows;

    third.dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", third);

    // The lower half of the first row, the gap under it, the upper half of the second: one mark, on the first row's lower side.
    for (const [target, y] of [[first, 7], [view.host, 12], [second, 16]] as const) {
        drag("dragover", target, y);
        assert.equal(first.getAttribute("data-ui-row-drop"), "after");
        assert.equal(second.hasAttribute("data-ui-row-drop"), false);
        assert.equal(real<{ style: { getPropertyValue(name: string): string } }>(first).style.getPropertyValue("--ui-row-drop-offset"), "2px");
    }

    // Before the first row there is no row ahead of it: the line stays at its edge, inside it.
    drag("dragover", first, 2);
    assert.equal(first.getAttribute("data-ui-row-drop"), "before");
    assert.equal(real<{ style: { getPropertyValue(name: string): string } }>(first).style.getPropertyValue("--ui-row-drop-offset"), "-1px");

    drag("drop", second, 16);
    assert.deepEqual(view.moves, [1]);
});

test("an ungrouped view's row goes anywhere in the list, by the keys and by a drag", () => {
    const view = list();

    new ItemsReorderEngine({ root: real(view.root) });
    altKey(view.root, "ArrowDown");

    view.rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", view.rows[0]);
    drag("drop", view.rows[2], 27);

    assert.deepEqual(view.moves, [2, 2]);
});

test("a drag over a long list reads its rows once, and again only after they change or scroll", () => {
    const view = list();
    const row = (index: number): FakeElement => Object.assign(FakeElement.of("ui-items-view__item", { "data-ui-key": `k${index}` }), { rect: { left: 0, top: index * 10, width: 100, height: 10 } });
    const rows = Array.from({ length: 200 }, (_, index) => row(index));
    const count = { reads: 0, searches: 0 };

    view.host.replaceChildren(...rows);

    // Every box read of a row, and every search of the root for the drop's mark.
    for (const target of rows) {
        const box = target.getBoundingClientRect.bind(target);
        const boxes = target.getClientRects.bind(target);

        target.getBoundingClientRect = (): DOMRect => {
            count.reads++;
            return box();
        };
        target.getClientRects = (): unknown[] => {
            count.reads++;
            return boxes();
        };
    }

    const search = view.root.querySelectorAll.bind(view.root);

    view.root.querySelectorAll = (selector: string): FakeElement[] => {
        count.searches += selector.includes("data-ui-row-drop") ? 1 : 0;
        return search(selector);
    };

    new ItemsReorderEngine({ root: real(view.root) });
    rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", rows[0]);
    drag("dragover", rows[50], 507);
    count.reads = 0;
    count.searches = 0;

    // The same place again, then another: cached boxes answer both with zero layout reads, the root searched once for the move.
    drag("dragover", rows[50], 508);
    drag("dragover", rows[80], 807);

    assert.equal(count.reads, 0, `${count.reads} boxes read`);
    assert.equal(count.searches, 1);
    assert.equal(rows[80].getAttribute("data-ui-row-drop"), "after");

    // A row put in past the last: heard, the room under the list is its place.
    const added = row(200);

    view.host.append(added);
    report({ type: "childList", target: view.host });
    drag("dragover", view.host, 2015);

    assert.equal(added.getAttribute("data-ui-row-drop"), "after");

    // A scroll moves every box: they are read again.
    count.reads = 0;
    view.host.dispatchEvent(new FakeEvent("scroll"));
    drag("dragover", rows[10], 107);

    assert.ok(count.reads >= rows.length, `${count.reads} boxes read`);
});

test("a spacer resized for rows a host holds undrawn moves the rows a drag read; the drop's own mark on a row does not", () => {
    const view = list();
    const spacer = FakeElement.of("", { "data-ui-window-spacer": "top" });
    const rows = Array.from({ length: 20 }, (_, index) => Object.assign(FakeElement.of("ui-items-view__item", { "data-ui-key": `k${index}` }), { rect: { left: 0, top: index * 10, width: 100, height: 10 } }));
    const count = { reads: 0 };

    view.host.replaceChildren(spacer, ...rows);

    for (const target of rows) {
        const box = target.getBoundingClientRect.bind(target);

        target.getBoundingClientRect = (): DOMRect => {
            count.reads++;
            return box();
        };
    }

    new ItemsReorderEngine({ root: real(view.root) });
    rows[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", rows[0]);
    drag("dragover", view.host, 57);

    assert.equal(rows[5].getAttribute("data-ui-row-drop"), "after");

    // The mark is a style written on the row: no change in the rows, so they are not read again.
    count.reads = 0;
    report({ type: "attributes", target: rows[5], attributeName: "style" });
    drag("dragover", view.host, 57);

    assert.ok(count.reads < rows.length, `${count.reads} boxes read`);

    // Rows put in above the view and left undrawn: the top spacer alone grows, and every row stands lower by as much.
    spacer.style.height = "30px";

    for (const [index, row] of rows.entries())
        row.rect = { ...row.rect, top: 30 + index * 10 };

    report({ type: "attributes", target: spacer, attributeName: "style" });
    drag("dragover", view.host, 57);

    assert.equal(rows[2].getAttribute("data-ui-row-drop"), "after");
});

/** The list's rows each given the grip the renderer draws at a row's end, the host dragged by grips. */
function gripped(): List & { readonly grips: FakeElement[] } {
    const view = list();

    view.root.setAttribute("data-ui-rows-drag-handle", "");

    const grips = view.rows.map(row => {
        RowGripDecorator.decorate(real({ row, item: null, key: "", componentId: 5, ancestors: [], templates: null, renderer: null }));

        return row.children[row.children.length - 1];
    });

    return { ...view, grips };
}

test("a client-built row gets the grip the server writes: hidden from a screen reader, and focusable by nothing", () => {
    const [grip] = gripped().grips;

    assert.equal(grip.className, "ui-row__grip");
    assert.equal(grip.getAttribute("aria-hidden"), "true");
    assert.equal(grip.hasAttribute("role"), false);
    assert.equal(grip.hasAttribute("tabindex"), false);
    assert.equal(grip.hasAttribute("aria-label"), false);
});

test("a row that shows a grip is lifted by it alone, and the rest of the row keeps its press", () => {
    const view = gripped();
    const [first, , third] = view.rows;

    new ItemsReorderEngine({ root: real(view.root) });

    first.children[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    assert.notEqual(real<{ draggable?: boolean }>(first).draggable, true);

    view.grips[0].dispatchEvent(new FakePointerEvent("pointerdown"));
    assert.equal(real<{ draggable: boolean }>(first).draggable, true);

    drag("dragstart", first);
    drag("drop", third, 27);
    assert.deepEqual(view.moves, [2]);
});

test("a grip the host draws but does not show leaves the whole row to lift, as a wrapped tile's", () => {
    const view = gripped();

    for (const grip of view.grips)
        grip.laidOut = false;

    new ItemsReorderEngine({ root: real(view.root) });
    view.rows[0].children[0].dispatchEvent(new FakePointerEvent("pointerdown"));

    assert.equal(real<{ draggable: boolean }>(view.rows[0]).draggable, true);
});

test("a press on a grip gives the host the keyboard on the grip's row, so Alt+Down moves that row at once", () => {
    const view = gripped();

    new ItemsReorderEngine({ root: real(view.root) });
    view.grips[0].dispatchEvent(new FakePointerEvent("pointerdown"));

    assert.equal(fakeDocument.activeElement, view.root);
    assert.equal(view.rows[0].hasAttribute("data-ui-row-focus"), true);
    assert.equal(view.rows[1].hasAttribute("data-ui-row-focus"), false);

    assert.equal(altKey(view.root, "ArrowDown").defaultPrevented, true);
    assert.deepEqual(view.moves, [1]);
});

test("a row's move carries its index after its keys, and a tree's move keeps its chain", () => {
    const dynamicParameters = itemMoveEvent().registration.dynamicParameters;

    assert.ok(dynamicParameters !== undefined);

    const context = { component: real<Element>(null), componentId: 6, dynamicParameters: ["outer", "b"] };

    assert.deepEqual(dynamicParameters({ ...context, domEvent: new CustomEvent("move", { detail: { index: 2 } }) }), ["outer", "b", 2]);
    assert.equal(dynamicParameters({ ...context, domEvent: new Event("move") }), null);
});

/** The pipeline as far as a move needs it: the event taken, then its command answered, with or without the server's Move. */
function pipeline(view: List): { readonly answer: (serverMove: { readonly key: string; readonly index: number } | null) => void } {
    const mover = {
        indexOf: (_: Element, key: string): number | null => {
            const at = shown(view).indexOf(key);

            return at < 0 ? null : at;
        },
        move: (_: Element, key: string, index: number): void => {
            const row = view.host.children.find(child => child.getAttribute("data-ui-key") === key)!;
            const rest = view.host.children.filter(child => child !== row);

            view.host.insertBefore(row, rest[index] ?? null);
        }
    };
    const host = real<Element>(view.host);
    const moves = new PendingMoves(mover);
    const registration = itemMoveEvent({ ahead: (target, key, index) => moves.ahead(target, key, index), settle: move => moves.settle(move), resort: () => undefined }).registration;
    const taken: Event[] = [];

    view.root.addEventListener("move", domEvent => {
        const context = { domEvent: real<Event>(domEvent), component: real<Element>(view.root), componentId: 6, dynamicParameters: [] };

        registration.started?.(context);
        taken.push(context.domEvent);
    });

    return {
        answer: serverMove => {
            const domEvent = taken.shift()!;

            if (serverMove !== null)
                moves.around(host, [serverMove.key], () => mover.move(host, serverMove.key, serverMove.index));

            registration.completed?.({ domEvent, component: real<Element>(view.root), componentId: 6, dynamicParameters: [], dispatched: true, success: serverMove !== null });
        }
    };
}

function shown(view: List): string[] {
    return view.host.children.map(row => row.getAttribute("data-ui-key") ?? "");
}

test("Alt+Down moves the row at once, and the server's Move to the same place leaves it there", () => {
    const view = list();
    const page = pipeline(view);

    new ItemsReorderEngine({ root: real(view.root) });
    altKey(view.root, "ArrowDown");

    assert.deepEqual(shown(view), ["a", "c", "b"]);

    page.answer({ key: "b", index: 2 });

    assert.deepEqual(shown(view), ["a", "c", "b"]);
});

test("a dropped row stands in its new place as it lands, before the server answers", () => {
    const view = list();
    const page = pipeline(view);
    const [first, , third] = view.rows;

    new ItemsReorderEngine({ root: real(view.root) });
    first.dispatchEvent(new FakePointerEvent("pointerdown"));
    drag("dragstart", first);
    drag("dragover", third, 27);
    drag("drop", third, 27);

    assert.deepEqual(shown(view), ["b", "c", "a"]);

    page.answer({ key: "a", index: 2 });

    assert.deepEqual(shown(view), ["b", "c", "a"]);
});

test("a move the server refuses or fails puts the row back, and one it puts elsewhere goes there", () => {
    const refused = list();
    const refusing = pipeline(refused);

    new ItemsReorderEngine({ root: real(refused.root) });
    altKey(refused.root, "ArrowUp");

    assert.deepEqual(shown(refused), ["b", "a", "c"]);

    refusing.answer(null);

    assert.deepEqual(shown(refused), ["a", "b", "c"]);

    const elsewhere = list();
    const moving = pipeline(elsewhere);

    new ItemsReorderEngine({ root: real(elsewhere.root) });
    altKey(elsewhere.root, "ArrowUp");
    moving.answer({ key: "b", index: 2 });

    assert.deepEqual(shown(elsewhere), ["a", "c", "b"]);
});

test("a second Alt+Down before the first is answered moves on from where the first left the row", () => {
    const view = list();
    const page = pipeline(view);

    view.rows[1].removeAttribute("data-ui-row-focus");
    view.rows[0].setAttribute("data-ui-row-focus", "");
    new ItemsReorderEngine({ root: real(view.root) });
    altKey(view.root, "ArrowDown");
    altKey(view.root, "ArrowDown");

    assert.deepEqual(view.moves, [1, 2]);
    assert.deepEqual(shown(view), ["b", "c", "a"]);

    page.answer({ key: "a", index: 1 });
    page.answer({ key: "a", index: 2 });

    assert.deepEqual(shown(view), ["b", "c", "a"]);
});

test("a tree's move, which carries no index, moves nothing ahead", () => {
    const view = list();
    const ahead: unknown[] = [];
    const registration = itemMoveEvent(real({ ahead: (...args: unknown[]) => ahead.push(args), settle: () => undefined, resort: () => undefined })).registration;
    const domEvent = new FakeEvent("move");

    domEvent.target = view.rows[0].children[0];
    registration.started?.({ domEvent: real<Event>(domEvent), component: real<Element>(view.root), componentId: 6, dynamicParameters: [] });

    assert.deepEqual(ahead, []);
});

test("a tab's move, which its strip already shows, takes the strip back to the order its data holds once answered, refused or not", () => {
    const strip = new FakeElement("div");
    const tab = new FakeElement("div");
    const resorted: unknown[] = [];
    const registration = itemMoveEvent(real({ ahead: () => assert.fail("a tab is no list's row to move ahead"), settle: () => undefined, resort: (host: unknown) => resorted.push(host) })).registration;
    const domEvent = new CustomEvent("move", { detail: { index: 0 } });

    tab.classList.add("ui-tab-item");
    strip.setAttribute("data-ui-items-host", "");
    strip.append(tab);
    Object.defineProperty(domEvent, "target", { value: tab });

    const context = { domEvent: real<Event>(domEvent), component: real<Element>(tab), componentId: 6, dynamicParameters: ["a"] };

    registration.started?.(context);
    assert.deepEqual(resorted, []);

    registration.completed?.({ ...context, dispatched: true, success: false });
    assert.deepEqual(resorted, [strip]);
});

test("dragging a table row lifts its rowheader cell content as a compact pictureSource, falling back to the first visible data cell", () => {
    const host = FakeElement.of("ui-table__host", { "data-ui-items-host": "" });
    const scroll = FakeElement.of("ui-table__scroll").append(host);
    const root = FakeElement.of("ui-table", { "data-ui-id": "5", "data-ui-rows-draggable": "" }).append(scroll);

    const headerTitle = FakeElement.of("ui-text", { "data-ui-id": "10" });
    const rowHeaderCell = FakeElement.of("ui-table__cell", { "data-ui-table-column": "0", role: "rowheader" }).append(headerTitle);
    const otherCell = FakeElement.of("ui-table__cell", { "data-ui-table-column": "1" }).append(FakeElement.of("ui-text"));
    const headerRow = FakeElement.of("ui-table__row", { "data-ui-key": "a" }).append(rowHeaderCell, otherCell);

    headerRow.rect = { left: 0, top: 40, width: 800, height: 32 };
    rowHeaderCell.rect = { left: 0, top: 40, width: 200, height: 32 };
    headerTitle.rect = { left: 12, top: 46, width: 90, height: 20 };

    const selectCell = FakeElement.of("ui-table__cell", { "data-ui-table-column": "0", "data-ui-table-select": "" }).append(FakeElement.of("ui-checkbox"));
    const hiddenCell = FakeElement.of("ui-table__cell", { "data-ui-table-column": "1", "data-ui-table-cell-hidden": "" }).append(FakeElement.of("ui-text"));
    const visibleTitle = FakeElement.of("ui-text", { "data-ui-id": "11" });
    const visibleCell = FakeElement.of("ui-table__cell", { "data-ui-table-column": "2" }).append(visibleTitle);
    const fallbackRow = FakeElement.of("ui-table__row", { "data-ui-key": "b" }).append(selectCell, hiddenCell, visibleCell);

    fallbackRow.rect = { left: 0, top: 72, width: 800, height: 32 };
    selectCell.rect = { left: 0, top: 72, width: 32, height: 32 };
    hiddenCell.rect = { left: 32, top: 72, width: 100, height: 32 };
    visibleCell.rect = { left: 32, top: 72, width: 200, height: 32 };
    visibleTitle.rect = { left: 44, top: 78, width: 80, height: 20 };

    host.append(headerRow, fallbackRow);
    fakeDocument.body.replaceChildren(root);
    new ItemsReorderEngine({ root: real(root) });

    headerRow.dispatchEvent(new FakePointerEvent("pointerdown"));
    const startHeader = Object.assign(new FakeDragEvent("dragstart"), { clientX: 700, clientY: 56 });

    headerRow.dispatchEvent(startHeader);
    assert.equal(startHeader.dataTransfer.image?.element, headerTitle);
    headerRow.dispatchEvent(new FakeDragEvent("dragend"));

    fallbackRow.dispatchEvent(new FakePointerEvent("pointerdown"));
    const startFallback = Object.assign(new FakeDragEvent("dragstart"), { clientX: 700, clientY: 88 });

    fallbackRow.dispatchEvent(startFallback);
    assert.equal(startFallback.dataTransfer.image?.element, visibleTitle);
    fallbackRow.dispatchEvent(new FakeDragEvent("dragend"));
});

test("table row pictureSource honours visual column order, skips no-row-drag cells, finds a second visible rowheader, and ignores verdict overlays", () => {
    const host = FakeElement.of("ui-table__host", { "data-ui-items-host": "" });
    const scroll = FakeElement.of("ui-table__scroll").append(host);
    const root = FakeElement.of("ui-table", { "data-ui-id": "5", "data-ui-rows-draggable": "", "data-ui-table-hidden": "1" }).append(scroll);

    real<{ style: { setProperty(name: string, value: string): void } }>(root).style.setProperty("--ui-table-order-2", "1");
    real<{ style: { setProperty(name: string, value: string): void } }>(root).style.setProperty("--ui-table-order-3", "0");

    const detailChevron = FakeElement.of("ui-table__cell ui-data-grid__cell--detail", { "data-ui-table-column": "0", "data-ui-no-row-drag": "" }).append(FakeElement.of("ui-button"));
    const hiddenHeader = FakeElement.of("ui-table__cell", { "data-ui-table-column": "1", role: "rowheader" }).append(FakeElement.of("ui-text"));
    const secondHeaderTitle = FakeElement.of("ui-data-grid-cell", {}, "span");
    const verdictOverlay = FakeElement.of("ui-data-grid__verdict", {}, "span").append(FakeElement.of("", { "data-ui-validation-message": "" }, "span"));
    const secondHeader = FakeElement.of("ui-table__cell", { "data-ui-table-column": "2", role: "rowheader" }).append(secondHeaderTitle, verdictOverlay);
    const reorderedLeading = FakeElement.of("ui-table__cell", { "data-ui-table-column": "3" }).append(FakeElement.of("ui-text"));
    const rowWithSecondHeader = FakeElement.of("ui-table__row", { "data-ui-key": "a" }).append(detailChevron, hiddenHeader, secondHeader, reorderedLeading);

    for (const part of [rowWithSecondHeader, detailChevron, hiddenHeader, secondHeader, secondHeaderTitle, reorderedLeading])
        part.rect = { left: 0, top: 40, width: 120, height: 32 };

    const plainDetail = FakeElement.of("ui-table__cell ui-data-grid__cell--detail", { "data-ui-table-column": "0", "data-ui-no-row-drag": "" }).append(FakeElement.of("ui-button"));
    const authoredFirst = FakeElement.of("ui-table__cell", { "data-ui-table-column": "2" }).append(FakeElement.of("ui-text", { "data-ui-id": "20" }));
    const visuallyFirstTitle = FakeElement.of("ui-data-grid-cell", {}, "span");
    const visuallyFirstVerdict = FakeElement.of("ui-data-grid__verdict", {}, "span").append(FakeElement.of("", { "data-ui-validation-message": "" }, "span"));
    const visuallyFirst = FakeElement.of("ui-table__cell", { "data-ui-table-column": "3" }).append(visuallyFirstTitle, visuallyFirstVerdict);
    const reorderedRow = FakeElement.of("ui-table__row", { "data-ui-key": "b" }).append(plainDetail, authoredFirst, visuallyFirst);

    for (const part of [reorderedRow, plainDetail, authoredFirst, visuallyFirst, visuallyFirstTitle, authoredFirst.children[0]])
        part.rect = { left: 0, top: 72, width: 120, height: 32 };

    host.append(rowWithSecondHeader, reorderedRow);
    fakeDocument.body.replaceChildren(root);
    new ItemsReorderEngine({ root: real(root) });

    rowWithSecondHeader.dispatchEvent(new FakePointerEvent("pointerdown"));
    const startSecondHeader = Object.assign(new FakeDragEvent("dragstart"), { clientX: 400, clientY: 56 });

    rowWithSecondHeader.dispatchEvent(startSecondHeader);
    assert.equal(startSecondHeader.dataTransfer.image?.element, secondHeaderTitle);
    rowWithSecondHeader.dispatchEvent(new FakeDragEvent("dragend"));

    reorderedRow.dispatchEvent(new FakePointerEvent("pointerdown"));
    const startReordered = Object.assign(new FakeDragEvent("dragstart"), { clientX: 400, clientY: 88 });

    reorderedRow.dispatchEvent(startReordered);
    assert.equal(startReordered.dataTransfer.image?.element, visuallyFirstTitle);
    reorderedRow.dispatchEvent(new FakeDragEvent("dragend"));
});

test("vertical stack ItemsView lifts a compact template pill when wide or gripped, and keeps narrow cards whole", () => {
    function stack(width: number, withGrip: boolean): { readonly root: FakeElement; readonly row: FakeElement; readonly content: FakeElement; readonly grip: FakeElement | null } {
        const content = FakeElement.of("ui-text", { "data-ui-id": "10" });
        const grip = withGrip ? FakeElement.of("ui-row__grip", {}, "span") : null;
        const row = FakeElement.of("ui-items-view__item", { "data-ui-key": "a" }).append(content);

        if (grip !== null) {
            grip.rect = { left: width - 24, top: 40, width: 20, height: 28 };
            row.append(grip);
        }

        content.rect = { left: 8, top: 44, width: 120, height: 20 };
        row.rect = { left: 0, top: 40, width, height: 28 };

        const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(row);
        const attributes: Record<string, string> = { "data-ui-id": "5", "data-ui-rows-draggable": "" };

        if (withGrip)
            attributes["data-ui-rows-drag-handle"] = "";

        const root = FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", attributes).append(host);

        return { root, row, content, grip };
    }

    const wide = stack(640, false);
    const gripped = stack(220, true);
    const narrow = stack(220, false);
    const scope = FakeElement.of("page").append(wide.root, gripped.root, narrow.root);

    fakeDocument.body.replaceChildren(scope);
    new ItemsReorderEngine({ root: real(scope) });

    wide.row.dispatchEvent(new FakePointerEvent("pointerdown"));
    const startWide = Object.assign(new FakeDragEvent("dragstart"), { clientX: 500, clientY: 54 });

    wide.row.dispatchEvent(startWide);
    assert.equal(startWide.dataTransfer.image?.element, wide.content);
    wide.row.dispatchEvent(new FakeDragEvent("dragend"));

    gripped.grip!.dispatchEvent(new FakePointerEvent("pointerdown"));
    const startGripped = Object.assign(new FakeDragEvent("dragstart"), { clientX: 204, clientY: 54 });

    gripped.row.dispatchEvent(startGripped);
    assert.equal(startGripped.dataTransfer.image?.element, gripped.content);
    gripped.row.dispatchEvent(new FakeDragEvent("dragend"));

    narrow.row.dispatchEvent(new FakePointerEvent("pointerdown"));
    const startNarrow = Object.assign(new FakeDragEvent("dragstart"), { clientX: 80, clientY: 54 });

    narrow.row.dispatchEvent(startNarrow);
    assert.equal(startNarrow.dataTransfer.image?.element, narrow.row);
    narrow.row.dispatchEvent(new FakeDragEvent("dragend"));
});
