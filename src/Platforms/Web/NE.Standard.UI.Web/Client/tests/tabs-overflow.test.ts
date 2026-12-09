// A tabs strip that does not fit: the captions past its room are hidden behind the "…" list, which lists every tab — the hidden
// ones among them — and a strip laid out again keeps them hidden there, not dropped from the fit and out of reach; Tab from the list
// closes it and goes on from the "…".

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

const Overflowed = "ui-tab-caption--overflowed";

// The window's keydown listeners, which hear a key before the document does: an open list's Tab closes it there.
const windowKeys: ((domEvent: unknown) => void)[] = [];

installFakeDom({
    window: { addEventListener: (type: string, listener: (domEvent: unknown) => void) => type === "keydown" && windowKeys.push(listener), setTimeout, innerWidth: 1280, innerHeight: 900 },
    // The stylesheet's one rule the fit reads back: a caption past the room is display: none.
    getComputedStyle: (element: FakeElement) => ({ display: element.classes.has(Overflowed) ? "none" : "flex", transform: "none", filter: "none", perspective: "none", getPropertyValue: () => "" }),
    MutationObserver: class {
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
    },
    Event: class {
        public readonly type: string;

        public constructor(type: string) {
            this.type = type;
        }
    }
});

const { TabsEngine } = await import("../src/interactions/tabs-engine.ts");

function header(key: string, title: string): FakeElement {
    const element = FakeElement.of("ui-tab-caption", { "data-ui-tab-key": key }, "button");

    element.textContent = title;
    element.rect = { left: 0, top: 0, width: 100, height: 32 };

    return element;
}

function strip(): { root: FakeElement; headers: FakeElement[]; button: FakeElement } {
    const headers = [header("profile", "Profile"), header("notifications", "Notifications"), header("security", "Security")];
    const button = FakeElement.of("ui-tab-overflow", {}, "button");
    const room = FakeElement.of("ui-tabs__strip").append(...headers, button);
    const root = FakeElement.of("ui-tabs", { "data-ui-tabs-selected": "profile" }).append(room);

    button.rect = { left: 0, top: 0, width: 30, height: 32 };
    room.rect = { left: 0, top: 0, width: 250, height: 32 };
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(root);

    return { root, headers, button };
}

const { root, headers, button } = strip();

new TabsEngine({ root: real<ParentNode>(fakeDocument.body) });

test("the caption past the room is hidden and the \"…\" shows", () => {
    assert.deepEqual(headers.map(caption => caption.classes.has(Overflowed)), [false, false, true]);
    assert.equal(root.classes.has("ui-tabs--overflowing"), true);
});

test("a strip laid out again keeps the hidden caption hidden behind the \"…\", rather than fitting without it", () => {
    headers[1].dispatchEvent(new FakeEvent("click"));
    headers[0].dispatchEvent(new FakeEvent("click"));

    assert.deepEqual(headers.map(caption => caption.classes.has(Overflowed)), [false, false, true]);
    assert.equal(root.classes.has("ui-tabs--overflowing"), true);
});

test("the \"…\" lists every tab, the hidden one among them, and picking it brings it onto the strip", () => {
    button.dispatchEvent(new FakeEvent("click"));

    const menu = fakeDocument.body.querySelector(".ui-tab-overflow__menu");
    const entries = menu?.querySelectorAll(".ui-tab-overflow__entry") ?? [];

    assert.deepEqual(entries.map(entry => entry.textContent), ["Profile", "Notifications", "Security"]);

    entries[2].dispatchEvent(new FakeEvent("click"));

    assert.equal(root.getAttribute("data-ui-tabs-selected"), "security");
    assert.equal(headers[2].classes.has(Overflowed), false);
    assert.equal(root.classes.has("ui-tabs--overflowing"), true);
});

test("Tab from the list closes it and gives the focus back to the \"…\", where the browser's Tab goes on from", () => {
    button.dispatchEvent(new FakeEvent("click"));

    const menu = fakeDocument.body.querySelector(".ui-tab-overflow__menu");
    const entry = fakeDocument.activeElement;

    assert.equal(menu?.contains(entry), true);

    const tab = new FakeKeyboardEvent("Tab", entry);

    windowKeys.forEach(listener => listener(tab));
    entry?.dispatchEvent(tab);

    assert.equal(menu?.classes.has("ui-tab-overflow__menu--open"), false);
    assert.equal(fakeDocument.activeElement, button);
    assert.equal(tab.defaultPrevented, false);
});

test("when trailing actions leave too little room for even the selected caption and \"…\", actions wrap below and unwrap on tabs without actions", () => {
    const tokensHeader = header("tokens", "Context and tokens");
    const timingHeader = header("timing", "Speed and time");
    tokensHeader.rect = { left: 0, top: 0, width: 140, height: 28 };
    timingHeader.rect = { left: 0, top: 0, width: 120, height: 28 };

    const overflowBtn = FakeElement.of("ui-tab-overflow", {}, "button");
    overflowBtn.rect = { left: 0, top: 0, width: 28, height: 28 };

    const detailGroup = FakeElement.of("ui-button-group");
    detailGroup.rect = { left: 0, top: 0, width: 148, height: 26 };

    const tabActions = FakeElement.of("ui-tabs__tab-actions", { "data-ui-tab-actions": "tokens" }).append(detailGroup);
    const actionsBox = FakeElement.of("ui-tabs__actions").append(tabActions);
    actionsBox.rect = { left: 152, top: 0, width: 148, height: 26 };

    const room = FakeElement.of("ui-tabs__strip").append(tokensHeader, timingHeader, overflowBtn);
    const statsRoot = FakeElement.of("ui-tabs", { "data-ui-tabs-selected": "tokens" }).append(
        FakeElement.of("ui-tabs__band").append(room, actionsBox),
        FakeElement.of("ui-tabs__pages").append(
            FakeElement.of("ui-tabs__page", { "data-ui-tab-page": "tokens" }),
            FakeElement.of("ui-tabs__page", { "data-ui-tab-page": "timing" })
        )
    );

    // Simulate flex-basis: 100% (300px) when wrapped or actions are hidden vs 144px beside the 148px actions + 8px gap.
    Object.defineProperty(room, "clientWidth", {
        get: () => statsRoot.classes.has("ui-tabs--actions-wrapped") || actionsBox.hidden ? 300 : 144
    });

    const scope = FakeElement.of("host").append(statsRoot);
    new TabsEngine({ root: real<ParentNode>(scope) });

    // 140 + 28 = 168 > 144: actions wrap onto their own row so both captions (140 + 120 = 260 <= 300) fit cleanly on row 1.
    assert.equal(statsRoot.classes.has("ui-tabs--actions-wrapped"), true);
    assert.equal(statsRoot.classes.has("ui-tabs--overflowing"), false);
    assert.equal(tokensHeader.classes.has(Overflowed), false);
    assert.equal(timingHeader.classes.has(Overflowed), false);

    // Switching to "timing" hides `actionsBox`, freeing the full 300px without needing `ui-tabs--actions-wrapped`.
    timingHeader.dispatchEvent(new FakeEvent("click"));
    assert.equal(actionsBox.hidden, true);
    assert.equal(statsRoot.classes.has("ui-tabs--actions-wrapped"), false);
    assert.equal(statsRoot.classes.has("ui-tabs--overflowing"), false);
});
