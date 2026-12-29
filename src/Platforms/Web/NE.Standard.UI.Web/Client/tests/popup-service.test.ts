// A package's popup through `popups.open`: owned as the framework's own — its owner the anchor where none is named, refused to an
// owner that cannot keep it (told `owner`, a microtask later, as a dismissal is), told why the framework closed it, and never told
// of a close the package asked for itself.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, innerWidth: 1280, innerHeight: 900 },
    getComputedStyle: () => ({ transform: "none", filter: "none", perspective: "none", direction: "ltr" }),
    ResizeObserver: class {
        public observe(): void {
        }

        public unobserve(): void {
        }
    }
});

const { createPopups, closeOwnedPopups } = await import("../src/interactions/popup-service.ts");
const popups = createPopups({ findEveryComponent: () => [] });

function scene(ownerClasses = ""): { anchor: FakeElement; popup: FakeElement; outside: FakeElement } {
    const anchor = FakeElement.of(ownerClasses, {}, "button");
    const popup = new FakeElement();
    const outside = new FakeElement("button");

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(FakeElement.of("", { "data-ui-id": "1" }).append(anchor, popup), outside);

    return { anchor, popup, outside };
}

function press(target: FakeElement): void {
    const path: FakeElement[] = [];

    for (let current: FakeElement | null = target; current !== null; current = current.parent)
        path.push(current);

    fakeDocument.documentElement.dispatchEvent(Object.assign(new FakeEvent("pointerdown"), { target, button: 0, composedPath: () => path }));
}

const options = (reasons: string[], owner?: FakeElement) => ({
    placement: "bottom-start" as const,
    gap: 4,
    owner: owner === undefined ? undefined : real(owner),
    onDismiss: (reason: string) => reasons.push(reason)
});

test("an owner that cannot keep the popup gets none, and hears so as a dismissal, after the call returns", async () => {
    const { anchor, popup } = scene("ui-disabled");
    const reasons: string[] = [];

    popups.open(real(anchor), real(popup), options(reasons));

    // The anchor stood in for the owner none was named for.
    assert.deepEqual(reasons, []);
    await Promise.resolve();
    assert.deepEqual(reasons, ["owner"]);
});

test("a press outside closes it and says so; the anchor's own press is inside", () => {
    const { anchor, popup, outside } = scene();
    const reasons: string[] = [];

    popups.open(real(anchor), real(popup), options(reasons));
    press(anchor);

    assert.deepEqual(reasons, []);

    press(outside);

    assert.deepEqual(reasons, ["outside"]);
});

test("a close the package asks for itself raises no dismissal", async () => {
    const { anchor, popup, outside } = scene();
    const reasons: string[] = [];
    const handle = popups.open(real(anchor), real(popup), options(reasons));

    handle.close();
    press(outside);
    await Promise.resolve();

    assert.deepEqual(reasons, []);
});

test("closeOwnedPopups closes an SVG-anchored popup that opened with itself as owner", async () => {
    const popup = FakeElement.of("ui-chart-tooltip");
    const reasons: string[] = [];
    const svgAnchor = real<Element>({
        isConnected: true,
        parentElement: real(fakeDocument.body),
        contains: () => false,
        closest: () => null,
        matches: () => false,
        hasAttribute: () => false,
        getClientRects: () => [{ left: 10, top: 10, width: 20, height: 20 }],
        getBoundingClientRect: () => ({ left: 10, top: 10, right: 30, bottom: 30, width: 20, height: 20, x: 10, y: 10, toJSON: () => ({}) })
    });

    fakeDocument.body.replaceChildren(popup);
    popups.open(svgAnchor, real(popup), { placement: "top-start", gap: 4, onDismiss: reason => reasons.push(reason) });
    assert.equal(popups.isHolding(real(popup)), true);

    closeOwnedPopups();
    assert.equal(popups.isHolding(real(popup)), false);
    await Promise.resolve();
    assert.deepEqual(reasons, ["owner"]);
});
