import assert from "node:assert/strict";
import test from "node:test";
import { clearDeferredAssetCacheForTests, mountDeferredSurface } from "../src/interactions/deferred-surface.ts";
import { FakeElement, installFakeDom, real } from "./fake-dom.ts";

installFakeDom({
    window: {
        setTimeout: globalThis.setTimeout.bind(globalThis),
        clearTimeout: globalThis.clearTimeout.bind(globalThis)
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
