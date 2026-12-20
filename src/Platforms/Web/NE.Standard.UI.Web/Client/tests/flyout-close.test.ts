// A flyout whose owner is only out of sight — a tab's page not shown, a closed dialog, a fold — stays open to its IsOpen and the server,
// raising nothing, and is placed once in sight again without taking the keyboard; one open at the page's start in such a place waits
// so too. A flyout the page takes down — its owner disabled or gone — tells its two-way IsOpen and raises no close; a person's dismissal does.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

// Every observer the engines leave, which a test tells that the page changed.
const observers: (() => void)[] = [];

installFakeDom({
    window: { addEventListener: () => undefined, removeEventListener: () => undefined, setTimeout, innerWidth: 1280, innerHeight: 900 },
    getComputedStyle: () => ({ transform: "none", filter: "none", perspective: "none", direction: "ltr", display: "block", getPropertyValue: () => "" }),
    MutationObserver: class {
        private readonly callback: (records: MutationRecord[]) => void;

        public constructor(callback: (records: MutationRecord[]) => void) {
            this.callback = callback;
            // A change of an attribute somewhere above, as the browser reports a class or `hidden` written.
            observers.push(() => this.callback([real<MutationRecord>({ type: "attributes", target: fakeDocument.body, attributeName: "class", addedNodes: [], removedNodes: [] })]));
        }

        public observe(): void {
        }

        public disconnect(): void {
        }
    },
    ResizeObserver: class {
        public observe(): void {
        }

        public unobserve(): void {
        }
    }
});

const { FlyoutInteractionEngine } = await import("../src/interactions/flyout-interaction-engine.ts");

new FlyoutInteractionEngine({ root: real<ParentNode>(fakeDocument.body) });

/** A flyout inside a box, its anchor's button and its panel's. */
function flyoutIn(box: FakeElement, open = false): { flyout: FakeElement; anchorButton: FakeElement; panelButton: FakeElement } {
    const anchorButton = new FakeElement("button");
    const panelButton = new FakeElement("button");
    const flyout = FakeElement.of(open ? "ui-flyout ui-flyout--open" : "ui-flyout", { "data-ui-id": "5" }).append(FakeElement.of("ui-flyout__anchor").append(anchorButton), FakeElement.of("ui-flyout__content").append(panelButton));

    box.append(flyout);

    return { flyout, anchorButton, panelButton };
}

/** An open flyout inside a box on the page, and the events it raised once open. */
function openFlyout(): { box: FakeElement; flyout: FakeElement; heard: string[] } {
    const box = new FakeElement();
    const { flyout, anchorButton } = flyoutIn(box);
    const heard: string[] = [];

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(box);
    anchorButton.dispatchEvent(new FakeEvent("click"));

    assert.equal(flyout.classes.has("ui-flyout--open"), true);

    for (const name of ["toggle", "close", "open"])
        flyout.addEventListener(name, () => heard.push(name));

    return { box, flyout, heard };
}

function changed(): void {
    for (const observer of [...observers])
        observer();
}

test("a flyout put out of sight stays open, raising nothing, and is placed again once in sight, the keyboard left where it is", () => {
    const { box, flyout, heard } = openFlyout();
    const outside = new FakeElement("button");

    fakeDocument.body.append(outside);
    box.laidOut = false;
    changed();

    assert.equal(flyout.classes.has("ui-flyout--open"), true);
    assert.deepEqual(heard, []);

    outside.focus();
    box.laidOut = true;
    changed();

    assert.equal(flyout.classes.has("ui-flyout--open"), true);
    assert.equal(flyout.children[0].children[0].getAttribute("aria-expanded"), "true");
    assert.equal(fakeDocument.activeElement, outside);
    assert.deepEqual(heard, []);
});

test("a flyout open at the page's start in a place out of sight waits, open, and is placed once it shows", () => {
    const box = new FakeElement();
    const { flyout, anchorButton } = flyoutIn(box, true);
    const heard: string[] = [];

    box.laidOut = false;
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(box);
    flyout.addEventListener("toggle", () => heard.push("toggle"));
    new FlyoutInteractionEngine({ root: real<ParentNode>(box) });

    assert.equal(flyout.classes.has("ui-flyout--open"), true);
    assert.equal(anchorButton.getAttribute("aria-expanded"), null);

    box.laidOut = true;
    changed();

    assert.equal(anchorButton.getAttribute("aria-expanded"), "true");
    assert.deepEqual(heard, []);
});

test("a flyout whose owner turned disabled closes and raises no close, which the server would refuse", () => {
    const { flyout, heard } = openFlyout();

    flyout.classes.add("ui-disabled");
    changed();

    assert.equal(flyout.classes.has("ui-flyout--open"), false);
    assert.deepEqual(heard, ["toggle"]);
});

test("a flyout the page takes down with its owner tells its IsOpen and raises no close: the person dismissed nothing", () => {
    const { box, flyout, heard } = openFlyout();

    box.remove();
    changed();

    assert.equal(flyout.classes.has("ui-flyout--open"), false);
    assert.deepEqual(heard, ["toggle"]);
});

test("a flyout the person dismisses with its anchor raises its close", () => {
    const { flyout, heard } = openFlyout();

    flyout.children[0].children[0].dispatchEvent(new FakeEvent("click"));

    assert.equal(flyout.classes.has("ui-flyout--open"), false);
    assert.deepEqual(heard, ["toggle", "close"]);
});

test("a closed flyout holding an inert template mounts its content on first open and invokes onMount once", () => {
    const box = new FakeElement();
    const anchorButton = new FakeElement("button");
    const panelButton = new FakeElement("button");
    const content = FakeElement.of("ui-flyout__content");
    const template = FakeElement.of("", { "data-ui-flyout-template": "" }, "template") as FakeElement & { content: FakeElement; replaceWith(node: FakeElement): void };
    const mounted: HTMLElement[] = [];

    template.content = panelButton;
    template.replaceWith = (node: FakeElement): void => {
        const index = content.children.indexOf(template);

        if (index >= 0) {
            content.children.splice(index, 1);
            content.append(node);
        }
    };
    content.append(template);

    const flyout = FakeElement.of("ui-flyout", { "data-ui-id": "12" }).append(FakeElement.of("ui-flyout__anchor").append(anchorButton), content);

    box.append(flyout);
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(box);
    new FlyoutInteractionEngine({ root: real<ParentNode>(box), onMount: surface => mounted.push(surface) });

    assert.deepEqual(content.children, [template]);
    assert.deepEqual(mounted, []);

    anchorButton.dispatchEvent(new FakeEvent("click"));

    assert.equal(flyout.classes.has("ui-flyout--open"), true);
    assert.deepEqual(content.children, [panelButton]);
    assert.equal(mounted.length, 1);
    assert.equal(fakeDocument.activeElement, panelButton);

    anchorButton.dispatchEvent(new FakeEvent("click"));
    anchorButton.dispatchEvent(new FakeEvent("click"));

    assert.equal(mounted.length, 1);
});

test("mounting one row's lazy flyout replays its buffered sink updates and populates row bindings while sibling rows stay held", async () => {
    const { DomRegistry } = await import("../src/addressing/dom-registry.ts");
    const { ItemsTemplateRegistry } = await import("../src/items/items-template-registry.ts");
    const { CollectionSinkRegistry } = await import("../src/updates/collection-sinks.ts");
    const { UpdateProcessor } = await import("../src/updates/update-processor.ts");

    const buildLazyRow = (key: string): { row: FakeElement; content: FakeElement; sink: FakeElement; mount: () => void } => {
        const sink = FakeElement.of("ui-chart", { "data-ui-id": "44", "data-ui-pc": "1", "data-ui-collection-sink": "chart" });
        const fragment = new FakeElement("fragment").append(sink);
        const content = FakeElement.of("ui-flyout__content");
        const template = FakeElement.of("", { "data-ui-flyout-template": "" }, "template") as FakeElement & { content: FakeElement; replaceWith(...nodes: FakeElement[]): void };

        template.content = fragment;
        template.replaceWith = (...nodes: FakeElement[]): void => {
            const index = content.children.indexOf(template);

            if (index >= 0) {
                content.children.splice(index, 1);
                content.append(...nodes);
            }
        };
        content.append(template);

        const flyout = FakeElement.of("ui-flyout", { "data-ui-id": "42", "data-ui-pc": "1" }).append(FakeElement.of("ui-flyout__anchor"), content);
        const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key, "data-ui-pc": "1" }).append(flyout);

        return { row, content, sink, mount: () => template.replaceWith(...fragment.children) };
    };

    const itemTemplateSink = FakeElement.of("ui-chart", { "data-ui-id": "44", "data-ui-pc": "1", "data-ui-collection-sink": "chart" });
    const itemFlyoutFragment = new FakeElement("fragment").append(itemTemplateSink);
    const itemFlyoutTemplate = Object.assign(FakeElement.of("", { "data-ui-flyout-template": "" }, "template"), { content: itemFlyoutFragment });
    const itemTemplateRoot = FakeElement.of("ui-items-view__item", { "data-ui-pc": "1" }).append(
        FakeElement.of("ui-flyout", { "data-ui-id": "42", "data-ui-pc": "1" }).append(FakeElement.of("ui-flyout__content").append(itemFlyoutTemplate))
    );
    const itemTemplate = Object.assign(FakeElement.of("", { "data-ui-template": "default" }, "template"), { content: new FakeElement("fragment").append(itemTemplateRoot) });

    const rowA = buildLazyRow("a");
    const rowB = buildLazyRow("b");
    const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(rowA.row, rowB.row);
    const view = FakeElement.of("ui-items-view", { "data-ui-id": "40" }).append(itemTemplate, host);
    const root = FakeElement.of("page").append(view);

    fakeDocument.body.replaceChildren(root);

    const dom = new DomRegistry(real<ParentNode>(root));
    const templates = new ItemsTemplateRegistry(dom);
    const sinks = new CollectionSinkRegistry();
    const populated: Element[] = [];
    const delivered: { readonly target: Element; readonly keys: readonly unknown[]; readonly items: readonly unknown[] }[] = [];

    sinks.register({
        kind: "chart",
        handler: change => {
            delivered.push({ target: change.component, keys: change.dynamicParameters, items: change.items.map(entry => entry.item) });
        }
    });

    const processor = new UpdateProcessor(
        real({ metadata: { items: [] }, getItemValues: () => [], getItemsTemplateMetadata: () => undefined, getItemsFilterSortMetadata: () => undefined }),
        real({ addValueChangeHandler: () => undefined, replayComponents: () => undefined }),
        real({ forgetRows: () => undefined, forgetHost: () => undefined }),
        real({
            setRowFiller: () => undefined,
            populateMountedSurface: (surface: Element) => populated.push(surface)
        }),
        templates,
        dom,
        real({ sync: () => undefined, remove: () => undefined }),
        sinks,
        real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
    );

    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Reset", component: { id: 44, dynamicParameters: ["a"] }, items: [{ key: "0", index: 0, item: { y: 2 } }] },
            { kind: "CollectionChange", action: "Reset", component: { id: 44, dynamicParameters: ["b"] }, items: [{ key: "0", index: 0, item: { y: 8 } }] }
        ]
    });

    assert.equal(delivered.length, 0);

    rowA.mount();
    processor.mountDialogSurface(real(rowA.content));

    assert.deepEqual(populated, [rowA.content]);
    assert.deepEqual(delivered, [{ target: rowA.sink, keys: ["a"], items: [{ y: 2 }] }]);

    rowB.mount();
    processor.mountDialogSurface(real(rowB.content));

    assert.deepEqual(populated, [rowA.content, rowB.content]);
    assert.deepEqual(delivered, [
        { target: rowA.sink, keys: ["a"], items: [{ y: 2 }] },
        { target: rowB.sink, keys: ["b"], items: [{ y: 8 }] }
    ]);

    // Master `<template data-ui-template="default">` no longer pins `waitingDialogSinks` once live row flyouts have opened.
    const internal = processor as unknown as {
        readonly waitingDialogComponents: ReadonlySet<number>;
        readonly waitingDialogSinks: ReadonlySet<number>;
        readonly heldSinkUpdates: ReadonlyMap<number, readonly unknown[]>;
    };
    assert.equal(internal.waitingDialogComponents.size, 0);
    assert.equal(internal.waitingDialogSinks.size, 0);
    assert.equal(internal.heldSinkUpdates.size, 0);

    // Removing a newly inserted row whose flyout never opened purges its buffered sink updates and clears `waitingDialogSinks`.
    const rowC = buildLazyRow("c");
    host.append(rowC.row);
    (processor as unknown as { refreshWaitingSurfaces(): void }).refreshWaitingSurfaces();
    assert.equal(internal.waitingDialogSinks.has(44), true);

    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Reset", component: { id: 44, dynamicParameters: ["c"] }, items: [{ key: "0", index: 0, item: { y: 16 } }] }
        ]
    });
    assert.equal(internal.heldSinkUpdates.has(44), true);

    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Remove", component: { id: 40, dynamicParameters: [] }, items: [{ key: "c" }] }
        ]
    });

    assert.equal(internal.heldSinkUpdates.has(44), false);
    assert.equal(internal.waitingDialogSinks.size, 0);
    assert.equal(internal.waitingDialogComponents.size, 0);

    // Root-scoped shared sink updates (`dynamicParameters: []`) arriving while zero rows exist are still buffered via `isTemplateSink`
    // without polluting `waitingDialogSinks`, and replay when a future row mounts its deferred flyout.
    host.children.length = 0;
    (processor as unknown as { refreshWaitingSurfaces(): void }).refreshWaitingSurfaces();
    assert.equal(internal.waitingDialogSinks.size, 0);

    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Reset", component: { id: 44, dynamicParameters: [] }, items: [{ key: "shared", index: 0, item: { y: 32 } }] }
        ]
    });
    assert.equal(internal.heldSinkUpdates.has(44), true);

    const rowD = buildLazyRow("d");
    rowD.sink.removeAttribute("data-ui-pc");
    host.append(rowD.row);
    dom.invalidate(real(host));
    rowD.mount();
    delivered.length = 0;
    processor.mountDialogSurface(real(rowD.content));

    assert.deepEqual(delivered, [{ target: rowD.sink, keys: [], items: [{ y: 32 }] }]);
});
