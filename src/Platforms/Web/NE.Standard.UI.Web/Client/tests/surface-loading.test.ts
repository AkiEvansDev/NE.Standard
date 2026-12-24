import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, FakeEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

let nextTimerId = 1;
const timers = new Map<number, () => void>();

installFakeDom({
    window: {
        addEventListener: () => undefined,
        setTimeout: (handler: () => void) => {
            const id = nextTimerId++;

            timers.set(id, handler);
            return id;
        },
        clearTimeout: (id: number) => {
            timers.delete(id);
        }
    }
});

const { beginSurfaceCommandLoading, clearSurfaceLoading, findLoadingSurface, OpenEvent } = await import("../src/interactions/surface-loading.ts");
const { DialogEngine } = await import("../src/interactions/dialog-engine.ts");

function flushAllTimers(): void {
    for (const [id, handler] of [...timers.entries()]) {
        timers.delete(id);
        handler();
    }
}

test("subtle surface loading waits for the pending delay before mounting the three-dot wave and leaves content interactive", () => {
    timers.clear();

    const body = FakeElement.of("ui-container", { "data-ui-id": "10" });
    const surface = FakeElement.of("ui-dialog__surface").append(body);

    fakeDocument.body.replaceChildren(surface);

    const end = beginSurfaceCommandLoading(real(surface), "subtle", 150);

    assert.equal(surface.getAttribute("aria-busy"), "true");
    assert.equal(surface.hasAttribute("data-ui-surface-loading"), false);
    assert.equal(surface.querySelector(".ui-surface-loader"), null);
    assert.equal(body.hasAttribute("inert"), false);

    flushAllTimers();

    assert.equal(surface.getAttribute("data-ui-surface-loading"), "subtle");
    const loader = surface.querySelector(".ui-surface-loader");
    assert.ok(loader !== null);
    assert.equal(loader.querySelectorAll(".ui-surface-loader__dot").length, 3);
    assert.equal(body.hasAttribute("inert"), false);

    end();

    assert.equal(surface.hasAttribute("aria-busy"), false);
    assert.equal(surface.hasAttribute("data-ui-surface-loading"), false);
    assert.equal(surface.querySelector(".ui-surface-loader"), null);
});

test("fresh surface loading mounts the three-dot wave on frame 0, marks stale content inert, and reveals on completion", () => {
    timers.clear();

    const handle = FakeElement.of("ui-sheet__handle");
    const body = FakeElement.of("ui-container", { "data-ui-id": "11" });
    const surface = FakeElement.of("ui-dialog__surface").append(handle, body);

    fakeDocument.body.replaceChildren(surface);

    const end = beginSurfaceCommandLoading(real(surface), "fresh", 150);

    assert.equal(surface.getAttribute("aria-busy"), "true");
    assert.equal(surface.getAttribute("data-ui-surface-loading"), "fresh");
    assert.ok(surface.querySelector(".ui-surface-loader") !== null);
    assert.equal(body.hasAttribute("inert"), true);
    assert.equal(handle.hasAttribute("inert"), false);

    end();

    assert.equal(body.hasAttribute("inert"), false);
    assert.equal(surface.hasAttribute("data-ui-surface-loading"), false);
    assert.equal(surface.hasAttribute("data-ui-surface-reveal"), true);

    flushAllTimers();

    assert.equal(surface.hasAttribute("data-ui-surface-reveal"), false);
});

test("OpenEvent tracks side-drawer and flyout open commands and clears cleanly if closed early", () => {
    timers.clear();

    const drawerContent = FakeElement.of("ui-stack-panel", { "data-ui-id": "20" });
    const drawer = FakeElement.of("", { "data-ui-region": "left-side" }).append(drawerContent);
    const flyoutPanel = FakeElement.of("ui-flyout__content");
    const flyout = FakeElement.of("ui-flyout", { "data-ui-id": "21" }).append(FakeElement.of("ui-flyout__anchor"), flyoutPanel);

    fakeDocument.body.replaceChildren(drawer, flyout);

    assert.equal(findLoadingSurface(real(drawerContent)), real(drawer));
    assert.equal(findLoadingSurface(real(flyout)), real(flyoutPanel));

    const openDrawerEvent = new FakeEvent("open") as unknown as Event;

    OpenEvent.registration.started!({
        domEvent: openDrawerEvent,
        component: real(drawerContent),
        componentId: 20,
        dynamicParameters: [],
        metadata: { eventId: 1, componentId: 20, eventName: "open" }
    });
    flushAllTimers();

    assert.equal(drawer.getAttribute("data-ui-surface-loading"), "subtle");
    assert.ok(drawer.querySelector(".ui-surface-loader") !== null);

    clearSurfaceLoading(real(drawer));
    assert.equal(drawer.hasAttribute("data-ui-surface-loading"), false);
    assert.equal(drawer.querySelector(".ui-surface-loader"), null);

    OpenEvent.registration.completed!({
        domEvent: openDrawerEvent,
        component: real(drawerContent),
        componentId: 20,
        dynamicParameters: [],
        metadata: { eventId: 1, componentId: 20, eventName: "open" },
        dispatched: true,
        success: true
    });
});

test("DialogEngine.open captures frame-0 openings and dispatches open on the dialog content root", () => {
    const content = FakeElement.of("ui-container", { "data-ui-id": "30" });
    const surface = FakeElement.of("ui-dialog__surface", { "data-ui-surface-loading-mode": "fresh" }).append(content);
    const dialog = FakeElement.of("ui-dialog", { "data-ui-dialog": "editor", hidden: "" }).append(surface);
    const root = FakeElement.of("page").append(dialog);

    fakeDocument.body.replaceChildren(root);

    let openFired = 0;

    content.addEventListener("open", () => {
        openFired++;
    });

    const engine = new DialogEngine({ root: real(root) });
    const captured = engine.captureOpened(() => engine.open("editor"));

    assert.equal(captured.result, true);
    assert.equal(openFired, 1);
    assert.equal(captured.opened.length, 1);
    assert.equal(captured.opened[0].key, "editor");
    assert.equal(captured.opened[0].mode, "fresh");
    assert.equal(captured.opened[0].newlyOpened, true);
});

test("surface loader wave keyframes animate only transform and opacity on the compositor", async () => {
    const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
    const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;
    const match = /@keyframes ui-surface-dot-wave\s*\{([\s\S]*?\}\s*\})/.exec(css);

    assert.ok(match !== null, "ui-surface-dot-wave keyframes missing from compiled stylesheet");
    assert.doesNotMatch(match[1], /background-position|top:|margin|height|width/);
    assert.match(match[1], /transform:\s*translateY/);
    assert.match(match[1], /opacity:/);
    assert.match(css, /:where\(\[data-ui-region\]\[data-ui-surface-loading\]\),\s*:where\(\.ui-tabs__page\[data-ui-surface-loading\]\)\s*\{\s*position:\s*relative;\s*\}/);
});
