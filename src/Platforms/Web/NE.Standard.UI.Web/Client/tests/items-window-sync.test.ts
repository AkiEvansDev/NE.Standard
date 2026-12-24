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
