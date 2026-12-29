// A context menu: opened by the pointer it holds the keyboard itself with no entry current, the first arrow entering at the near
// end; opened by a key its first entry takes it. Closed, the focus goes back to what held it, else to its owner — never the page's
// body —, as the opening's, the pointer's or a key's, whatever closed it; a closing press on nothing focusable is swallowed; a menu
// opened over one still fading cuts that fade short. A row's own menu waiting to be wanted is drawn by the press that asks for it,
// past the refusals, and opens once the page's engines took it in.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

class FakeMouseEvent extends FakeEvent {
    public readonly clientX = 10;
    public readonly clientY = 10;
    public readonly button: number;

    public constructor(type: string, target: FakeElement, button = 2) {
        super(type);
        this.target = target;
        this.button = button;
    }

    public composedPath(): FakeElement[] {
        return pathOf(this.target);
    }
}

class FakeCustomEvent extends FakeEvent {
    public readonly detail: unknown;

    public constructor(type: string, init: { readonly detail?: unknown } = {}) {
        super(type);
        this.detail = init.detail;
    }
}

// The fades a test hands a menu, finished when a new menu takes its place.
class FakeTransition {
    public finished = false;

    public finish(): void {
        this.finished = true;
    }
}

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, innerWidth: 1280, innerHeight: 900 },
    MouseEvent: FakeMouseEvent,
    CustomEvent: FakeCustomEvent,
    CSSTransition: FakeTransition,
    // A menu asked for from the keyboard is placed under the box it was asked from, as an anchored popup.
    getComputedStyle: () => ({ transform: "none", filter: "none", perspective: "none", direction: "ltr" }),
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
    }
});

const { ContextMenuEngine, contextMenuAt, keyboardPlace, setLaterMenus } = await import("../src/interactions/context-menu-engine.ts");
const { MenuEngine } = await import("../src/interactions/menu-engine.ts");
const { noteKey, notePress } = await import("../src/interactions/popup-focus.ts");

new ContextMenuEngine({ root: real<ParentNode>(fakeDocument.body) });
new MenuEngine({ root: real<ParentNode>(fakeDocument.body) });

function pathOf(target: FakeElement | null): FakeElement[] {
    const path: FakeElement[] = [];

    for (let current = target; current !== null; current = current.parent)
        path.push(current);

    return path;
}

type Scene = { readonly card: FakeElement; readonly host: FakeElement; readonly entries: readonly FakeElement[]; readonly before: FakeElement };

function scene(): Scene {
    const caption = FakeElement.of("ui-menu-header", { "data-ui-menu-item-kind": "header" });
    const rename = FakeElement.of("ui-menu-item", { role: "menuitem", tabindex: "-1" });
    const duplicate = FakeElement.of("ui-menu-item", { role: "menuitem", tabindex: "-1" });
    const host = FakeElement.of("ui-context-menu", { "data-ui-context-menu": "", role: "menu" }).append(FakeElement.of("ui-menu").append(caption, rename, duplicate));
    const card = FakeElement.of("", { "data-ui-id": "7", "data-ui-context-menu-owner": "" }).append(new FakeElement("p"), host);
    const before = new FakeElement("button");

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(before, card);
    fakeDocument.activeElement = fakeDocument.body;

    return { card, host, entries: [rename, duplicate], before };
}

function openByPointer(at: Scene, on: FakeElement = at.card): void {
    notePress(real(on));
    on.dispatchEvent(new FakeMouseEvent("contextmenu", on));
}

function openByKey(at: Scene): void {
    noteKey(real<Event>(new FakeKeyboardEvent("ContextMenu")));
    at.card.dispatchEvent(new FakeMouseEvent("contextmenu", at.card));
}

function key(name: string): void {
    const event = new FakeKeyboardEvent(name, fakeDocument.activeElement);

    noteKey(real<Event>(event));
    fakeDocument.activeElement?.dispatchEvent(event);
}

function escape(): void {
    const event = new FakeKeyboardEvent("Escape", fakeDocument.activeElement);

    noteKey(real<Event>(event));
    fakeDocument.documentElement.dispatchEvent(event);
}

test("a menu the pointer opened holds the keyboard itself, no entry current and none a tab stop", () => {
    const at = scene();

    openByPointer(at);

    assert.equal(at.host.classes.has("ui-context-menu--open"), true);
    assert.equal(fakeDocument.activeElement, at.host);
    assert.deepEqual(at.entries.map(entry => entry.getAttribute("tabindex")), ["-1", "-1"]);
});

test("the first ArrowDown in a menu the pointer opened lands on its first entry, the first ArrowUp on its last", () => {
    const at = scene();

    openByPointer(at);
    key("ArrowDown");

    assert.equal(fakeDocument.activeElement, at.entries[0]);

    escape();
    openByPointer(at);
    key("ArrowUp");

    assert.equal(fakeDocument.activeElement, at.entries[1]);
    escape();
});

test("a menu a key opened gives its first entry the keyboard, the menu's one tab stop", () => {
    const at = scene();

    openByKey(at);

    assert.equal(fakeDocument.activeElement, at.entries[0]);
    assert.deepEqual(at.entries.map(entry => entry.getAttribute("tabindex")), ["0", "-1"]);
    escape();
});

test("Escape gives the focus back to what held it before the menu opened", () => {
    const at = scene();

    at.before.focus();
    openByPointer(at);
    escape();

    assert.equal(at.host.classes.has("ui-context-menu--open"), false);
    assert.equal(fakeDocument.activeElement, at.before);
});

test("a menu the pointer opened gives the focus back as the pointer's, even when Escape closed it: a list's row shows no keyboard look", () => {
    const at = scene();

    at.before.focus();
    openByPointer(at);
    escape();

    assert.equal(fakeDocument.activeElement, at.before);
    assert.equal(at.before.hasAttribute("data-ui-pointer-focus"), true);
});

test("a menu a key opened gives the focus back as the keyboard's", () => {
    const at = scene();

    at.before.focus();
    openByKey(at);
    escape();

    assert.equal(fakeDocument.activeElement, at.before);
    assert.equal(at.before.hasAttribute("data-ui-pointer-focus"), false);
});

test("with nothing held, Escape gives the focus to the owner, made focusable for that return alone, never to the body", () => {
    const at = scene();

    openByPointer(at);
    escape();

    assert.equal(fakeDocument.activeElement, at.card);
    assert.equal(at.card.getAttribute("tabindex"), "-1");

    at.before.focus();

    assert.equal(at.card.hasAttribute("tabindex"), false);
});

test("the press that closes the menu is swallowed where it lands on nothing focusable, so the focus stays where the menu gave it back", () => {
    const at = scene();
    const ground = new FakeElement("p");
    const button = new FakeElement("button");

    fakeDocument.body.append(ground, button);
    at.before.focus();
    openByPointer(at);

    notePress(real(ground));
    fakeDocument.documentElement.dispatchEvent(Object.assign(new FakeMouseEvent("pointerdown", ground, 0), { composedPath: () => pathOf(ground) }));

    assert.equal(at.host.classes.has("ui-context-menu--open"), false);
    assert.equal(fakeDocument.activeElement, at.before);

    const onGround = new FakeMouseEvent("mousedown", ground, 0);
    const onButton = new FakeMouseEvent("mousedown", button, 0);

    fakeDocument.documentElement.dispatchEvent(onGround);
    fakeDocument.documentElement.dispatchEvent(onButton);

    assert.equal(onGround.defaultPrevented, true);
    assert.equal(onButton.defaultPrevented, false);
});

test("a menu opened over one still fading out ends that fade at once", () => {
    const at = scene();
    const fade = new FakeTransition();

    Object.assign(at.host, { getAnimations: () => [fade] });
    openByPointer(at);
    openByPointer(at);

    assert.equal(fade.finished, true);
    assert.equal(at.host.classes.has("ui-context-menu--open"), true);
    escape();
});

test("a table refusing menus refuses a nested component's in its rows, wherever its scroll box puts the host; so does a template's word", () => {
    const words = new FakeElement("p");
    const menu = FakeElement.of("ui-context-menu", { "data-ui-context-menu": "", role: "menu" }).append(FakeElement.of("ui-menu").append(FakeElement.of("ui-menu-item", { role: "menuitem", tabindex: "-1" })));
    const nested = FakeElement.of("", { "data-ui-id": "7", "data-ui-context-menu-owner": "" }).append(words, menu);
    const template = FakeElement.of("", { "data-ui-id": "5" }).append(nested);
    const row = FakeElement.of("ui-table__row", { "data-ui-key": "r1" }).append(FakeElement.of("ui-table__cell").append(template));
    const table = FakeElement.of("ui-table", { "data-ui-id": "4", "data-ui-no-context-menu": "" }).append(FakeElement.of("ui-table__scroll").append(FakeElement.of("", { "data-ui-items-host": "" }).append(row)));

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(table);

    assert.equal(contextMenuAt(real(words)), null);

    table.removeAttribute("data-ui-no-context-menu");
    assert.equal(contextMenuAt(real(words))?.menu, menu);

    // `CanShowContextMenu = false` on the row's template, rather than on the item.
    template.setAttribute("data-ui-no-context-menu", "");
    assert.equal(contextMenuAt(real(words)), null);
});

/** A row whose bubble's menu waits to be drawn, and the drawer the page names for it, counting what it drew. */
function waitingRow(): { readonly row: FakeElement; readonly bubble: FakeElement; readonly drawn: FakeElement[] } {
    const bubble = FakeElement.of("ui-surface", { "data-ui-id": "12", "data-ui-context-menu-owner": "", "data-ui-context-menu-later": "" }).append(new FakeElement("p"));
    const row = FakeElement.of("ui-items-view__item", { "data-ui-key": "m1" }).append(bubble);
    const drawn: FakeElement[] = [];

    setLaterMenus(owner => {
        const menu = FakeElement.of("ui-context-menu", { "data-ui-context-menu": "", role: "menu" }).append(FakeElement.of("ui-menu").append(FakeElement.of("ui-menu-item", { role: "menuitem", tabindex: "-1" })));

        real<FakeElement>(owner).append(menu).removeAttribute("data-ui-context-menu-later");
        drawn.push(menu);

        return real<HTMLElement>(menu);
    });

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(FakeElement.of("ui-items-view", { "data-ui-id": "10" }).append(FakeElement.of("", { "data-ui-items-host": "" }).append(row)));
    fakeDocument.activeElement = fakeDocument.body;

    return { row, bubble, drawn };
}

test("a row's menu waiting to be wanted is drawn by the right press there, and opens once the page has taken it in", async () => {
    const { bubble, drawn } = waitingRow();

    notePress(real(bubble));
    bubble.dispatchEvent(new FakeMouseEvent("contextmenu", bubble));

    assert.equal(drawn.length, 1);
    assert.equal(drawn[0].classes.has("ui-context-menu--open"), false);

    await Promise.resolve();

    assert.equal(drawn[0].classes.has("ui-context-menu--open"), true);
    escape();

    // Drawn, it stays: the next press opens it at once.
    notePress(real(bubble));
    bubble.dispatchEvent(new FakeMouseEvent("contextmenu", bubble));

    assert.equal(drawn.length, 1);
    assert.equal(drawn[0].classes.has("ui-context-menu--open"), true);
    escape();
    setLaterMenus(null);
});

test("a refused row's waiting menu is never drawn, nor an inert owner's", () => {
    const { row, bubble, drawn } = waitingRow();

    row.setAttribute("data-ui-no-context-menu", "");
    assert.equal(contextMenuAt(real(bubble)), null);

    row.removeAttribute("data-ui-no-context-menu");
    bubble.setAttribute("inert", "");
    assert.equal(contextMenuAt(real(bubble)), null);
    assert.deepEqual(drawn, []);

    bubble.removeAttribute("inert");
    assert.equal(contextMenuAt(real(bubble))?.menu, real<HTMLElement>(drawn[0]));
    setLaterMenus(null);
});

test("a menu asked for from a wrap list's tile, which holds its row's focus, is its row's, as a list's row holding the focus itself", () => {
    const tile = FakeElement.of("ui-button", { "data-ui-id": "11" }, "button");
    const row = FakeElement.of("ui-items-view__item", { role: "listitem", "data-ui-key": "a", "data-ui-row-focus": "", "data-ui-context-menu-owner": "" }).append(tile);
    const root = FakeElement.of("ui-items-view ui-items-view--wrap", { "data-ui-id": "5", role: "list", tabindex: "-1" })
        .append(FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(row));

    row.laidOut = false;
    fakeDocument.body.replaceChildren(root);
    tile.focus();

    assert.equal(keyboardPlace(), real<Element>(row));
});

test("clicking an inline more trigger next to a disabled menu entry does not fall through to an enclosing owner's context menu", () => {
    const outer = scene();
    const entry = FakeElement.of("ui-menu-item ui-disabled", { role: "menuitem", tabindex: "-1" }, "a");
    const more = FakeElement.of("ui-menu__item-more", { "data-ui-context-menu-trigger": "" }, "button");
    const wrapper = FakeElement.of("ui-menu__item", { "data-ui-key": "m1" }).append(entry, more);

    outer.card.append(wrapper);
    more.dispatchEvent(new FakeMouseEvent("click", more, 0));

    assert.equal(outer.host.classes.has("ui-context-menu--open"), false);
});
