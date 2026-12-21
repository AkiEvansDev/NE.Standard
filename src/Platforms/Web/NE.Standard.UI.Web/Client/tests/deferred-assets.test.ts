import assert from "node:assert/strict";
import test from "node:test";
import { clearDeferredAssetCacheForTests, hasPendingDeferredStylesheets, mountDeferredSurface, prefetchDeferredStylesheets } from "../src/interactions/deferred-surface.ts";
import { DialogEngine } from "../src/interactions/dialog-engine.ts";
import { FlyoutInteractionEngine } from "../src/interactions/flyout-interaction-engine.ts";
import { getLogLevel, setLogLevel } from "../src/metadata/logger.ts";
import { applyPrePaintPass } from "../src/rendering/pre-paint-pass.ts";
import { FakeElement, fakeDocument, fakeWindow, fakeWindowGlobals, installFakeDom, real } from "./fake-dom.ts";

installFakeDom({
    ...fakeWindowGlobals,
    window: {
        ...fakeWindow,
        setTimeout: globalThis.setTimeout.bind(globalThis),
        clearTimeout: globalThis.clearTimeout.bind(globalThis)
    },
    getComputedStyle: () => ({ transform: "none", filter: "none", perspective: "none", direction: "ltr", display: "block", getPropertyValue: () => "" }),
    ResizeObserver: class {
        public observe(): void {
        }

        public unobserve(): void {
        }

        public disconnect(): void {
        }
    }
});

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

test("mountDeferredSurface loads deferred add-on modules before invoking onMount hydration and caches loaded bundles", async () => {
    clearDeferredAssetCacheForTests();

    const root = new FakeElement("body");
    const deferredScript = new FakeElement("script");
    deferredScript.setAttribute("type", "application/json");
    deferredScript.setAttribute("data-ui-deferred-assets", "");
    deferredScript.textContent = JSON.stringify({
        css: ["/_ne/css/ui-code-input.css?v=1"],
        js: ["/_ne/js/ui-code-input.js?v=1"]
    });
    root.append(deferredScript);

    const surface = new FakeElement("div");
    surface.className = "ui-dialog__surface";
    const inner = FakeElement.of("", { "data-ui-id": "42" });
    surface.append(makeDeferredTemplate("data-ui-dialog-template", inner));
    root.append(surface);

    const imported: string[] = [];
    let resolveImport!: () => void;
    const importGate = new Promise<void>(resolve => {
        resolveImport = resolve;
    });
    let mountedHydrated = false;

    const didMount = mountDeferredSurface(
        real(surface),
        real(root),
        () => {
            mountedHydrated = true;
        },
        async href => {
            imported.push(href);
            await importGate;
        }
    );

    assert.equal(didMount, true);
    assert.equal(surface.children.includes(inner), true);
    assert.equal(mountedHydrated, false);
    assert.deepEqual(imported, ["/_ne/js/ui-code-input.js?v=1"]);

    resolveImport();
    await new Promise(resolve => setTimeout(resolve, 0));

    assert.equal(mountedHydrated, true);

    // Second deferred surface mounts and hydrates synchronously without re-importing the add-on bundle.
    const secondSurface = new FakeElement("div");
    secondSurface.append(makeDeferredTemplate("data-ui-flyout-template", new FakeElement("span")));
    root.append(secondSurface);

    let secondHydratedSync = false;
    mountDeferredSurface(
        real(secondSurface),
        real(root),
        () => {
            secondHydratedSync = true;
        },
        async href => {
            imported.push(href);
        }
    );

    assert.equal(secondHydratedSync, true);
    assert.equal(imported.length, 1);

    clearDeferredAssetCacheForTests();
});

test("per-template data-ui-deferred-assets loads only that surface's bundles and preserves pre-paint unwrapped tab assets", async () => {
    clearDeferredAssetCacheForTests();

    const root = FakeElement.of("", { "data-ui-root": "" }, "form");
    const imported: string[] = [];

    // Surface A requires only CodeInput; Surface B requires only Charts; Surface C requires no add-on bundles.
    const dialogSurface = FakeElement.of("ui-dialog__surface");
    const dialogTemplate = makeDeferredTemplate("data-ui-dialog-template", FakeElement.of("", { "data-ui-id": "10" }));
    dialogTemplate.setAttribute("data-ui-deferred-assets", JSON.stringify({ js: ["/_ne/js/ui-code-input.js?v=1"] }));
    dialogSurface.append(dialogTemplate);

    const tabs = FakeElement.of("ui-tabs", { "data-ui-address-key": "tab", "data-ui-tabs-selected": "overview", "data-ui-tabs-default": "overview" });
    const strip = FakeElement.of("ui-tabs__strip").append(
        FakeElement.of("ui-tab-caption ui-tab-caption--selected", { "data-ui-tab-key": "overview", "aria-selected": "true" }),
        FakeElement.of("ui-tab-caption", { "data-ui-tab-key": "charts", "aria-selected": "false" })
    );
    const overviewPage = FakeElement.of("ui-tabs__page", { "data-ui-tab-page": "overview" });
    const chartsPage = FakeElement.of("ui-tabs__page", { "data-ui-tab-page": "charts", hidden: "" });
    const chartsTemplate = makeDeferredTemplate("data-ui-tab-template", FakeElement.of("", { "data-ui-id": "20" }));
    chartsTemplate.setAttribute("data-ui-deferred-assets", JSON.stringify({ js: ["/_ne/js/ui-charts.js?v=1"] }));
    chartsPage.append(chartsTemplate);
    tabs.append(strip, overviewPage, chartsPage);

    const plainFlyout = FakeElement.of("ui-flyout__content").append(
        makeDeferredTemplate("data-ui-flyout-template", FakeElement.of("", { "data-ui-id": "30" }))
    );
    root.append(dialogSurface, tabs, plainFlyout);

    let plainMountedSync = false;
    mountDeferredSurface(real<HTMLElement>(plainFlyout), real<ParentNode>(root), () => { plainMountedSync = true; }, async href => { imported.push(href); });
    assert.equal(plainMountedSync, true);
    assert.equal(imported.length, 0);

    mountDeferredSurface(real<HTMLElement>(dialogSurface), real<ParentNode>(root), undefined, async href => { imported.push(href); });
    await new Promise(resolve => setTimeout(resolve, 0));
    assert.deepEqual(imported, ["/_ne/js/ui-code-input.js?v=1"]);

    // Pre-paint pass unwraps `?tab=charts` synchronously before boot, preserving `data-ui-deferred-assets` on `chartsPage` for `mountDeferredSurface`.
    applyPrePaintPass(real<Element>(root), real<Document>(fakeDocument), "?tab=charts");
    assert.equal(chartsPage.hasAttribute("data-ui-deferred-assets"), true);

    let tabHydrated = false;
    assert.equal(mountDeferredSurface(real<HTMLElement>(chartsPage), real<ParentNode>(root), () => { tabHydrated = true; }, async href => { imported.push(href); }), true);
    await new Promise(resolve => setTimeout(resolve, 0));

    assert.equal(tabHydrated, true);
    assert.equal(chartsPage.hasAttribute("data-ui-deferred-assets"), false);
    assert.deepEqual(imported, ["/_ne/js/ui-code-input.js?v=1", "/_ne/js/ui-charts.js?v=1"]);

    clearDeferredAssetCacheForTests();
});

test("failed deferred stylesheet removes its link tag without poisoning the cache and DialogEngine focuses after async onMount", async () => {
    clearDeferredAssetCacheForTests();
    const previousLogLevel = getLogLevel();
    setLogLevel("silent");

    try {

    const head = new FakeElement("head");
    const body = new FakeElement("body");
    const createdLinks: FakeElement[] = [];
    const customDoc = {
        head,
        body,
        location: { origin: "https://app.example" },
        createElement: (tag: string) => {
            const el = new FakeElement(tag);
            if (tag === "link")
                createdLinks.push(el);
            return el;
        },
        querySelector: (selector: string) => head.querySelector(selector) ?? body.querySelector(selector),
        querySelectorAll: (selector: string) => [...head.querySelectorAll(selector), ...body.querySelectorAll(selector)]
    };
    Object.assign(body, { ownerDocument: customDoc });

    const firstSurface = FakeElement.of("ui-flyout__content");
    const firstTemplate = makeDeferredTemplate("data-ui-flyout-template", new FakeElement("span"));
    firstTemplate.setAttribute("data-ui-deferred-assets", JSON.stringify({ css: ["/_ne/css/ui-charts.css?v=1"] }));
    firstSurface.append(firstTemplate);
    body.append(firstSurface);

    let firstMounted = false;
    mountDeferredSurface(real<HTMLElement>(firstSurface), real<ParentNode>(body), () => { firstMounted = true; });
    assert.equal(createdLinks.length, 1);
    assert.equal(head.children.includes(createdLinks[0]), true);

    createdLinks[0].dispatchEvent(real<Event>(new Event("error")));
    await new Promise(resolve => setTimeout(resolve, 0));

    assert.equal(firstMounted, true);
    assert.equal(head.children.length, 0);

    // Next surface requiring the same stylesheet retries because neither `head` nor `loadedDeferredSheets` was poisoned.
    const opener = new FakeElement("button");
    const dialog = FakeElement.of("ui-dialog", { "data-ui-dialog": "async-editor", "data-ui-dialog-modal": "", hidden: "" });
    const surface = FakeElement.of("ui-dialog__surface", { role: "dialog", tabindex: "-1" });
    const editorInput = new FakeElement("button");
    editorInput.disabled = true;
    const dialogTemplate = makeDeferredTemplate("data-ui-dialog-template", editorInput);
    dialogTemplate.setAttribute("data-ui-deferred-assets", JSON.stringify({
        css: ["/_ne/css/ui-charts.css?v=1"]
    }));
    surface.append(dialogTemplate);
    dialog.append(surface);

    fakeDocument.body.replaceChildren(opener, dialog);
    Object.assign(fakeDocument.body, { ownerDocument: customDoc });
    opener.focus();

    const engine = new DialogEngine({
        root: real<ParentNode>(fakeDocument.body),
        onMount: () => {
            // Simulates `UpdateProcessor.mountDialogSurface` or an add-on engine enabling the dialog's primary control during `onMount`.
            editorInput.disabled = false;
        }
    });

    assert.equal(engine.open("async-editor"), true);
    // While async assets load, focus is parked on `surface` and opener was captured for return focus.
    assert.equal(fakeDocument.activeElement, surface);
    assert.equal(createdLinks.length, 2);

    createdLinks[1].dispatchEvent(real<Event>(new Event("load")));
    await new Promise(resolve => setTimeout(resolve, 20));

    assert.equal(head.children.includes(createdLinks[1]), true);
    assert.equal(fakeDocument.activeElement, editorInput);

        engine.close("async-editor");
        assert.equal(fakeDocument.activeElement, opener);

        // Concurrent surfaces wait on in-flight `<link>` tags rather than mistaking them for loaded `<head>` stylesheets,
        // and a surface whose deferred load failed retains `data-ui-deferred-assets` so reopening retries.
        const slowSurfaceA = FakeElement.of("ui-flyout__content");
        const slowTemplateA = makeDeferredTemplate("data-ui-flyout-template", new FakeElement("span"));
        slowTemplateA.setAttribute("data-ui-deferred-assets", JSON.stringify({ css: ["/_ne/css/ui-slow.css?v=1"] }));
        slowSurfaceA.append(slowTemplateA);

        const slowSurfaceB = FakeElement.of("ui-flyout__content");
        const slowTemplateB = makeDeferredTemplate("data-ui-flyout-template", new FakeElement("span"));
        slowTemplateB.setAttribute("data-ui-deferred-assets", JSON.stringify({ css: ["/_ne/css/ui-slow.css?v=1"] }));
        slowSurfaceB.append(slowTemplateB);
        body.append(slowSurfaceA, slowSurfaceB);

        let mountedA = false;
        let mountedB = false;
        mountDeferredSurface(real<HTMLElement>(slowSurfaceA), real<ParentNode>(body), () => { mountedA = true; });
        assert.equal(createdLinks.length, 3);

        // While `createdLinks[2]` is still in `head` awaiting load/error, `slowSurfaceB` must NOT mount prematurely.
        mountDeferredSurface(real<HTMLElement>(slowSurfaceB), real<ParentNode>(body), () => { mountedB = true; });
        assert.equal(mountedB, false);

        createdLinks[2].dispatchEvent(real<Event>(new Event("error")));
        await new Promise(resolve => setTimeout(resolve, 0));
        assert.equal(mountedA, true);
        // `slowSurfaceA` preserved its manifest for retry, while `slowSurfaceB` queued its own retry link.
        assert.equal(slowSurfaceA.hasAttribute("data-ui-deferred-assets"), true);
        assert.equal(createdLinks.length, 4);

        createdLinks[3].dispatchEvent(real<Event>(new Event("load")));
        await new Promise(resolve => setTimeout(resolve, 0));
        assert.equal(mountedB, true);

        // Reopening `slowSurfaceA` now finds `/_ne/css/ui-slow.css` loaded and clears its retry attribute cleanly.
        let remountedA = false;
        assert.equal(mountDeferredSurface(real<HTMLElement>(slowSurfaceA), real<ParentNode>(body), () => { remountedA = true; }), true);
        assert.equal(remountedA, true);
        assert.equal(slowSurfaceA.hasAttribute("data-ui-deferred-assets"), false);

        // Disjoint deferred bundles mount independently in parallel without blocking on an unrelated slow asset.
        let finishSlowBundle: (() => void) | null = null;
        let independentMounted = false;
        const slowBundleSurface = FakeElement.of("ui-flyout__content");
        const slowBundleTemplate = makeDeferredTemplate("data-ui-flyout-template", new FakeElement("span"));
        slowBundleTemplate.setAttribute("data-ui-deferred-assets", JSON.stringify({ js: ["/_ne/js/ui-slow-bundle.js?v=1"] }));
        slowBundleSurface.append(slowBundleTemplate);

        const fastBundleSurface = FakeElement.of("ui-flyout__content");
        const fastBundleTemplate = makeDeferredTemplate("data-ui-flyout-template", new FakeElement("span"));
        fastBundleTemplate.setAttribute("data-ui-deferred-assets", JSON.stringify({ js: ["/_ne/js/ui-fast-bundle.js?v=1"] }));
        fastBundleSurface.append(fastBundleTemplate);
        body.append(slowBundleSurface, fastBundleSurface);

        mountDeferredSurface(real<HTMLElement>(slowBundleSurface), real<ParentNode>(body), undefined, () => new Promise<void>(resolve => {
            finishSlowBundle = resolve;
        }));
        mountDeferredSurface(real<HTMLElement>(fastBundleSurface), real<ParentNode>(body), () => { independentMounted = true; }, async () => { });

        await new Promise(resolve => setTimeout(resolve, 10));
        assert.equal(independentMounted, true);
        finishSlowBundle!();
        await new Promise(resolve => setTimeout(resolve, 0));
    }
    finally {
        Object.assign(fakeDocument.body, { ownerDocument: fakeDocument });
        setLogLevel(previousLogLevel);
        clearDeferredAssetCacheForTests();
    }
});

test("pre-paint pass injects deferred stylesheet links synchronously, hover prefetch warms CSS ahead of open, and Flyout waits for unloaded CSS before opening", async () => {
    clearDeferredAssetCacheForTests();

    const head = new FakeElement("head");
    const body = new FakeElement("body");
    const documentElement = new FakeElement("html");
    const createdLinks: (FakeElement & { sheet?: object | null })[] = [];
    const customDoc = {
        documentElement,
        head,
        body,
        defaultView: { innerWidth: 1440 },
        location: { origin: "https://app.example" },
        createElement: (tag: string) => {
            const el = Object.assign(new FakeElement(tag), tag === "link" ? { sheet: null as object | null } : {});
            if (tag === "link")
                createdLinks.push(el);
            return el;
        },
        querySelector: (selector: string) => head.querySelector(selector) ?? body.querySelector(selector),
        querySelectorAll: (selector: string) => [...head.querySelectorAll(selector), ...body.querySelectorAll(selector)]
    };
    Object.assign(body, { ownerDocument: customDoc });

    try {
        // 1. Pre-paint pass injects `<link rel="stylesheet">` into `head` before First Paint, and `mountDeferredSurface` reuses it while unsettled.
        const tabs = FakeElement.of("ui-tabs", { "data-ui-address-key": "tab", "data-ui-tabs-selected": "overview", "data-ui-tabs-default": "overview" });
        const strip = FakeElement.of("ui-tabs__strip").append(
            FakeElement.of("ui-tab-caption ui-tab-caption--selected", { "data-ui-tab-key": "overview", "aria-selected": "true" }),
            FakeElement.of("ui-tab-caption", { "data-ui-tab-key": "code", "aria-selected": "false" })
        );
        const overviewPage = FakeElement.of("ui-tabs__page", { "data-ui-tab-page": "overview" });
        const codePage = FakeElement.of("ui-tabs__page", { "data-ui-tab-page": "code", hidden: "" });
        const codeTemplate = makeDeferredTemplate("data-ui-tab-template", FakeElement.of("", { "data-ui-id": "21" }));
        codeTemplate.setAttribute("data-ui-deferred-assets", JSON.stringify({ css: ["/_ne/css/ui-code-input.css?v=1"] }));
        codePage.append(codeTemplate);
        tabs.append(strip, overviewPage, codePage);
        body.append(tabs);

        applyPrePaintPass(real<Element>(body), real<Document>(customDoc), "?tab=code");
        assert.equal(createdLinks.length, 1);
        assert.equal(createdLinks[0].getAttribute("href"), "/_ne/css/ui-code-input.css?v=1");

        let prePaintTabHydrated = false;
        mountDeferredSurface(real<HTMLElement>(codePage), real<ParentNode>(body), () => { prePaintTabHydrated = true; });
        assert.equal(createdLinks.length, 1, "mountDeferredSurface reuses the unsettled pre-paint link instead of duplicating it");
        assert.equal(prePaintTabHydrated, false);

        createdLinks[0].sheet = {};
        createdLinks[0].dispatchEvent(real<Event>(new Event("load")));
        await new Promise(resolve => setTimeout(resolve, 0));
        assert.equal(prePaintTabHydrated, true);

        // 2. Hover prefetch loads CSS without unwrapping `<template>`, clearing `hasPendingDeferredStylesheets`.
        const prefetchSurface = FakeElement.of("ui-flyout__content");
        const prefetchTemplate = makeDeferredTemplate("data-ui-flyout-template", FakeElement.of("", { "data-ui-id": "22" }));
        prefetchTemplate.setAttribute("data-ui-deferred-assets", JSON.stringify({
            css: ["/_ne/css/ui-data-grid.css?v=1"],
            js: ["/_ne/js/ui-data-grid.js?v=1"]
        }));
        prefetchSurface.append(prefetchTemplate);
        body.append(prefetchSurface);

        assert.equal(hasPendingDeferredStylesheets(real<Element>(prefetchSurface), real<ParentNode>(body)), true);
        prefetchDeferredStylesheets(real<Element>(prefetchSurface), real<ParentNode>(body));
        assert.equal(createdLinks.length, 2);
        assert.notEqual(prefetchSurface.querySelector("template"), null, "prefetch leaves template inert");

        createdLinks[1].sheet = {};
        createdLinks[1].dispatchEvent(real<Event>(new Event("load")));
        await new Promise(resolve => setTimeout(resolve, 0));
        assert.equal(hasPendingDeferredStylesheets(real<Element>(prefetchSurface), real<ParentNode>(body)), false);

        // 3. Flyout with unloaded CSS waits to show its popover until the stylesheet finishes loading.
        const trigger = FakeElement.of("ui-button", {}, "button");
        const anchor = FakeElement.of("ui-flyout__anchor").append(trigger);
        const flyoutContent = FakeElement.of("ui-flyout__content");
        const flyoutTemplate = makeDeferredTemplate("data-ui-flyout-template", FakeElement.of("", { "data-ui-id": "23" }));
        flyoutTemplate.setAttribute("data-ui-deferred-assets", JSON.stringify({ css: ["/_ne/css/ui-graph.css?v=1"] }));
        flyoutContent.append(flyoutTemplate);
        const flyout = FakeElement.of("ui-flyout").append(anchor, flyoutContent);
        fakeDocument.body.replaceChildren(flyout);
        Object.assign(fakeDocument.body, { ownerDocument: customDoc });

        let openedCount = 0;
        flyout.addEventListener("open", () => { openedCount++; });

        const flyoutEngine = new FlyoutInteractionEngine({ root: real<ParentNode>(fakeDocument.body) });
        trigger.click();

        assert.equal(flyout.classes.has("ui-flyout--open"), true);
        assert.equal(trigger.getAttribute("aria-expanded"), "false", "flyout stays unpresented while add-on CSS is still loading");
        assert.equal(flyoutContent.style.left ?? "", "", "popup placement measurement waits until add-on CSS loads");
        assert.equal(openedCount, 0);
        assert.equal(createdLinks.length, 3);

        createdLinks[2].sheet = {};
        createdLinks[2].dispatchEvent(real<Event>(new Event("load")));
        await new Promise(resolve => setTimeout(resolve, 0));

        assert.equal(trigger.getAttribute("aria-expanded"), "true", "flyout opens once add-on CSS has loaded");
        assert.notEqual(flyoutContent.style.left ?? "", "", "popup measures and positions once add-on CSS has loaded");
        assert.equal(openedCount, 1);
        flyoutEngine.dispose();
    }
    finally {
        Object.assign(fakeDocument.body, { ownerDocument: fakeDocument });
        clearDeferredAssetCacheForTests();
    }
});
