// A split button's list: opened by a press it holds the keyboard itself, the first arrow entering at the near end; opened by a key
// it starts on its first entry — ArrowUp on a closed opener on its last — and every opening starts afresh, not where the last one
// was left. It opens under the button from its end, unless the author placed it elsewhere.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, innerWidth: 1280, innerHeight: 900 },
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

const { clearLaterSplitMenus, setLaterSplitMenus, SplitButtonEngine } = await import("../src/interactions/split-button-engine.ts");
const { MenuEngine } = await import("../src/interactions/menu-engine.ts");
const { noteKey, notePress } = await import("../src/interactions/popup-focus.ts");

new SplitButtonEngine({ root: real<ParentNode>(fakeDocument.body) });
new MenuEngine({ root: real<ParentNode>(fakeDocument.body) });

type Scene = { readonly button: FakeElement; readonly toggle: FakeElement; readonly list: FakeElement; readonly entries: readonly FakeElement[] };

function scene(): Scene {
    const entries = ["restart", "stop", "remove"].map(name => FakeElement.of("ui-menu-item", { id: name, role: "menuitem" }));
    const list = FakeElement.of("ui-menu", { role: "menu" }).append(...entries);
    const toggle = FakeElement.of("ui-split-button__toggle", { "aria-haspopup": "menu" }, "button");
    const button = FakeElement.of("ui-split-button", { "data-ui-id": "4" }).append(
        FakeElement.of("ui-split-button__main", {}, "button"),
        toggle,
        FakeElement.of("ui-split-button__menu", { role: "presentation" }).append(list)
    );

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(button);
    toggle.focus();

    return { button, toggle, list, entries };
}

function key(name: string, target: FakeElement | null = fakeDocument.activeElement): void {
    const event = new FakeKeyboardEvent(name, target);

    noteKey(real<Event>(event));
    target?.dispatchEvent(event);
}

function press(at: Scene): void {
    notePress(real(at.toggle));
    at.toggle.dispatchEvent(new FakeEvent("click"));
}

function escape(): void {
    key("Escape", fakeDocument.documentElement);
}

test("a list a press opened holds the keyboard itself, and the first ArrowDown lands on its first entry", () => {
    const at = scene();

    press(at);

    assert.equal(at.button.classes.has("ui-split-button--open"), true);
    assert.equal(fakeDocument.activeElement, at.list);
    assert.deepEqual(at.entries.map(entry => entry.getAttribute("tabindex")), ["-1", "-1", "-1"]);

    key("ArrowDown");

    assert.equal(fakeDocument.activeElement, at.entries[0]);
    escape();
});

test("ArrowDown on the closed opener opens on the first entry, ArrowUp on the last", () => {
    const at = scene();

    key("ArrowDown");

    assert.equal(fakeDocument.activeElement, at.entries[0]);

    escape();
    at.toggle.focus();
    key("ArrowUp");

    assert.equal(fakeDocument.activeElement, at.entries[2]);
    escape();
});

test("a list opened again from the keyboard starts afresh, not on the entry the last opening was left on", () => {
    const at = scene();

    press(at);
    key("ArrowDown");
    key("ArrowDown");

    assert.equal(fakeDocument.activeElement, at.entries[1]);

    escape();
    at.toggle.focus();
    noteKey(real<Event>(new FakeKeyboardEvent("Enter")));
    at.toggle.dispatchEvent(new FakeEvent("click"));

    assert.equal(fakeDocument.activeElement, at.entries[0]);
    escape();
});

test("the list opens under the button from its end, or where the author placed it", () => {
    const placed = (attribute: string | null): string | undefined => {
        const at = scene();
        const menu = at.button.children[2];

        if (attribute !== null)
            at.button.setAttribute("data-ui-split-placement", attribute);

        press(at);
        const side = menu.getAttribute("data-ui-placement") ?? undefined;

        escape();

        return side;
    };

    assert.equal(placed(null), "bottom-end");
    assert.equal(placed("bottom-start"), "bottom-start");
});

test("the open list is called what its opener says", () => {
    const at = scene();

    at.toggle.setAttribute("aria-label", "More actions");
    press(at);

    assert.notEqual(at.toggle.id, "");
    assert.equal(at.list.getAttribute("aria-labelledby"), at.toggle.id);
    escape();
});

test("a row's split button draws its waiting menu on first open and opens it once the microtask settles", async () => {
    const entry = FakeElement.of("ui-menu-item", { id: "branch", role: "menuitem" });
    const list = FakeElement.of("ui-menu", { role: "menu" }).append(entry);
    const menu = FakeElement.of("ui-split-button__menu", { role: "presentation" }).append(list);
    const toggle = FakeElement.of("ui-split-button__toggle", { "aria-haspopup": "menu" }, "button");
    const button = FakeElement.of("ui-split-button", { "data-ui-id": "9", "data-ui-split-menu-later": "" }).append(
        FakeElement.of("ui-split-button__main", {}, "button"),
        toggle
    );
    let draws = 0;
    const draw = (owner: HTMLElement): HTMLElement | null => {
        draws++;
        real<FakeElement>(owner).removeAttribute("data-ui-split-menu-later");
        real<FakeElement>(owner).append(menu);
        return real<HTMLElement>(menu);
    };

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(button);
    setLaterSplitMenus(draw);

    try {
        toggle.focus();
        notePress(real(toggle));
        toggle.dispatchEvent(new FakeEvent("click"));

        assert.equal(draws, 1);
        assert.equal(button.classes.has("ui-split-button--open"), false, "waits a microtask for newly inserted menu observers");

        await Promise.resolve();

        assert.equal(button.classes.has("ui-split-button--open"), true);
        assert.equal(fakeDocument.activeElement, list);
        escape();
    }
    finally {
        clearLaterSplitMenus(draw);
    }
});

test("ArrowDown, ArrowUp and presses are refused when the button, its toggle or an ancestor container is disabled, loading or inert", () => {
    const at = scene();

    at.button.classes.add("ui-disabled");
    key("ArrowDown");
    key("ArrowUp");
    press(at);
    assert.equal(at.button.classes.has("ui-split-button--open"), false);

    at.button.classes.delete("ui-disabled");
    at.toggle.setAttribute("aria-disabled", "true");
    key("ArrowDown");
    assert.equal(at.button.classes.has("ui-split-button--open"), false);
    at.toggle.removeAttribute("aria-disabled");

    const wrapper = FakeElement.of("ui-container ui-loading");
    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(wrapper.append(at.button));
    at.toggle.focus();
    key("ArrowDown");
    assert.equal(at.button.classes.has("ui-split-button--open"), false);

    wrapper.classes.delete("ui-loading");
    wrapper.setAttribute("inert", "");
    key("ArrowUp");
    assert.equal(at.button.classes.has("ui-split-button--open"), false);

    wrapper.removeAttribute("inert");
    key("ArrowDown");
    assert.equal(at.button.classes.has("ui-split-button--open"), true);
    escape();
});
