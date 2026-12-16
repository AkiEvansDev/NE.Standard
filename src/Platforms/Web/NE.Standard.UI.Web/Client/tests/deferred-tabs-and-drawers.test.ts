import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

let viewportWidth = 1024;
const storage = new Map<string, string>();

const fakeStorage = {
    get length() {
        return storage.size;
    },
    key: (index: number) => [...storage.keys()][index] ?? null,
    getItem: (key: string) => storage.get(key) ?? null,
    setItem: (key: string, value: string) => {
        storage.set(key, value);
    },
    removeItem: (key: string) => {
        storage.delete(key);
    }
};

installFakeDom({
    getComputedStyle: () => ({ display: "block", visibility: "visible" }),
    window: {
        addEventListener: () => undefined,
        localStorage: fakeStorage,
        get innerWidth() {
            return viewportWidth;
        },
        matchMedia: (query: string) => ({
            matches: query.includes("1280") ? viewportWidth >= 1280 : true,
            addEventListener: () => undefined,
            removeEventListener: () => undefined
        })
    },
    localStorage: fakeStorage
});

const { TabsEngine } = await import("../src/interactions/tabs-engine.ts");
const { SideDrawerEngine } = await import("../src/interactions/side-drawer-engine.ts");
const { applyPrePaintPass } = await import("../src/rendering/pre-paint-pass.ts");

function makeDeferredTemplate(attribute: string, ...nodes: FakeElement[]): FakeElement {
    const fragment = new FakeElement("fragment").append(...nodes);
    const template = Object.assign(FakeElement.of("", { [attribute]: "" }, "template"), {
        content: fragment,
        replaceWith(replacement: FakeElement) {
            const parent = template.parentElement;

            if (parent === null)
                return;

            const index = parent.children.indexOf(template);

            if (index >= 0) {
                const inserted = replacement === fragment ? [...fragment.children] : [replacement];

                fragment.children.length = 0;
                parent.children.splice(index, 1);

                for (const child of inserted)
                    parent.append(child);
            }
        }
    });

    return template;
}

test("TabsEngine keeps unselected deferred tab templates inert on boot and mounts them once when selected", () => {
    const mounted: Element[] = [];
    const headerA = FakeElement.of("ui-tab-caption", { "data-ui-tab-key": "a" }, "button");
    const headerB = FakeElement.of("ui-tab-caption", { "data-ui-tab-key": "b" }, "button");
    const bodyA = FakeElement.of("ui-text", { "data-ui-id": "101" });
    const bodyB = FakeElement.of("ui-text", { "data-ui-id": "102" });
    const pageA = FakeElement.of("ui-tabs__page", { "data-ui-tab-page": "a" }).append(bodyA);
    const pageB = FakeElement.of("ui-tabs__page", { "data-ui-tab-page": "b", hidden: "" }).append(makeDeferredTemplate("data-ui-tab-template", bodyB));
    const tabs = FakeElement.of("ui-tabs", { "data-ui-tabs-selected": "a" }).append(
        FakeElement.of("ui-tabs__strip").append(headerA, headerB),
        FakeElement.of("ui-tabs__pages").append(pageA, pageB)
    );
    const root = FakeElement.of("page").append(tabs);

    fakeDocument.body.replaceChildren(root);

    const engine = new TabsEngine({ root: real(root), onMount: surface => mounted.push(surface) });

    assert.ok(engine !== null);
    assert.equal(mounted.length, 0);
    assert.equal(pageB.querySelector("[data-ui-id=\"102\"]"), null);

    headerB.dispatchEvent(new FakeEvent("click"));

    assert.equal(mounted.length, 1);
    assert.equal(mounted[0], real(pageB));
    assert.equal(pageB.hidden, false);
    assert.notEqual(pageB.querySelector("[data-ui-id=\"102\"]"), null);

    headerA.dispatchEvent(new FakeEvent("click"));
    headerB.dispatchEvent(new FakeEvent("click"));
    assert.equal(mounted.length, 1);
});

test("SideDrawerEngine keeps unpinned deferred drawer inert until first open and mounts it once", () => {
    storage.clear();
    viewportWidth = 1024;

    const mounted: Element[] = [];
    const toggle = FakeElement.of("ui-button", { "data-ui-id": "1", "data-ui-drawer-toggle": "left-side" }, "button");
    const drawerContent = FakeElement.of("ui-stack-panel", { "data-ui-id": "2", "data-ui-name": "chats-drawer" });
    const drawer = FakeElement.of("", { "data-ui-region": "left-side" }, "section").append(
        makeDeferredTemplate("data-ui-drawer-template", drawerContent)
    );
    const shell = FakeElement.of("", { "data-ui-root": "", "data-ui-side-drawers": "always" }, "form").append(
        FakeElement.of("", { "data-ui-region": "header" }, "section").append(toggle),
        drawer
    );

    fakeDocument.body.replaceChildren(shell);

    const engine = new SideDrawerEngine({ root: real(shell), onMount: surface => mounted.push(surface) });

    assert.ok(engine !== null);
    assert.equal(mounted.length, 0);
    assert.equal(drawer.querySelector("[data-ui-id=\"2\"]"), null);

    toggle.dispatchEvent(new FakeEvent("click"));

    assert.equal(mounted.length, 1);
    assert.equal(mounted[0], real(drawer));
    assert.equal(shell.getAttribute("data-ui-drawer-open"), "left-side");
    assert.notEqual(drawer.querySelector("[data-ui-id=\"2\"]"), null);
});

test("pre-paint pass unwraps a pinned deferred drawer synchronously at xl+ before first paint", () => {
    storage.clear();
    viewportWidth = 1440;
    storage.set("ne.ui:chats-drawer:boot", JSON.stringify({
        pinned: { root: true, attributes: { "data-ui-pinned-left-side": "" } }
    }));

    const drawerContent = FakeElement.of("ui-stack-panel", { "data-ui-id": "2", "data-ui-name": "chats-drawer" });
    const drawer = FakeElement.of("", { "data-ui-region": "left-side" }, "section").append(
        makeDeferredTemplate("data-ui-drawer-template", drawerContent)
    );
    const shell = FakeElement.of("", { "data-ui-root": "", "data-ui-side-drawers": "always" }, "form").append(drawer);

    fakeDocument.body.replaceChildren(shell);
    Object.assign(fakeDocument, { defaultView: { innerWidth: 1440 } });

    applyPrePaintPass(real(shell), real(fakeDocument));

    assert.equal(shell.hasAttribute("data-ui-pinned-left-side"), true);
    assert.notEqual(drawer.querySelector("[data-ui-id=\"2\"]"), null);
    assert.equal(drawer.querySelector("template"), null);
});
