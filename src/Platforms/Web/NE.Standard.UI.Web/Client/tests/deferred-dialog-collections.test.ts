// Lazy dialog surfaces (`<template data-ui-dialog-template>`): nested `UIBindingScope.Relative` collections (`Select.Options`, nested
// `ItemsView` / `Params`, and collection sinks) declared inside an item template inside a closed dialog must buffer updates sent in
// the same frame as `OpenDialogEffect` (before the dialog mounts), populate when `mountDialogSurface` runs, release their temporary
// held row buffers once mounted, and continue taking live updates directly once open.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, fakeDocument, installFakeDom, real } from "./fake-dom.ts";
import type { ServerUIUpdate } from "../src/metadata/metadata-index.ts";

function createTreeWalker(root: FakeElement): { nextNode(): FakeElement | null } {
    const order: FakeElement[] = [];
    const visit = (element: FakeElement): void => {
        for (const child of element.children) {
            order.push(child);
            visit(child);
        }
    };

    visit(root);

    return { nextNode: () => order.shift() ?? null };
}

function withAttributesList(element: FakeElement): FakeElement {
    const map = element.attributes;
    const list = new Proxy(map, {
        get: (target, property) => {
            if (property === "length")
                return target.size;

            if (typeof property === "string" && /^\d+$/.test(property)) {
                const [name, value] = [...target][Number(property)] ?? [];

                return name === undefined ? undefined : { name, value };
            }

            const member: unknown = Reflect.get(target, property, target);

            return typeof member === "function" ? (member as (...parameters: unknown[]) => unknown).bind(target) : member;
        }
    });

    Object.defineProperty(element, "attributes", { value: list });

    for (const child of element.children)
        withAttributesList(child);

    return element;
}

installFakeDom({
    NodeFilter: { SHOW_ELEMENT: 1 },
    window: { addEventListener: () => undefined, innerWidth: 1200, innerHeight: 800 }
});

const baseCreateElement = fakeDocument.createElement.bind(fakeDocument);
Object.assign(fakeDocument, {
    createTreeWalker,
    createElement: (tagName: string): FakeElement => withAttributesList(baseCreateElement(tagName))
});

const { mountDeferredSurface } = await import("../src/interactions/deferred-surface.ts");
const { DomRegistry } = await import("../src/addressing/dom-registry.ts");
const { ConverterRegistry } = await import("../src/extensions/converters.ts");
const { RowDecoratorRegistry } = await import("../src/items/row-decorators.ts");
const { DomOperationRegistry } = await import("../src/updates/dom-operation-registry.ts");
const { ItemsTemplateRegistry } = await import("../src/items/items-template-registry.ts");
const { ItemsTemplateRenderer } = await import("../src/items/items-template-renderer.ts");
const { PropertyStateStore } = await import("../src/state/property-state-store.ts");
const { CollectionSinkRegistry } = await import("../src/updates/collection-sinks.ts");
const { UpdateProcessor } = await import("../src/updates/update-processor.ts");
const { setLogLevel } = await import("../src/metadata/logger.ts");

const OuterListId = 10;
const OuterRowId = 11;
const OptionsSelectId = 20;
const OptionEntryId = 21;
const ParamsListId = 30;
const ParamEntryId = 31;
const ChartSinkId = 40;

function attachTemplateContent(template: FakeElement, content: FakeElement): FakeElement {
    const wrappedContent = withAttributesList(content);
    const cloneContent = FakeElement.prototype.cloneNode;

    wrappedContent.cloneNode = function (this: FakeElement, deep?: boolean): FakeElement {
        const copy = withAttributesList(cloneContent.call(this, false));

        if (deep) {
            for (const child of this.children)
                copy.append(clonePreservingTemplates(child));
        }

        return copy;
    };

    Object.defineProperty(template, "content", { value: wrappedContent, configurable: true });
    Object.assign(template, {
        replaceWith: (fragment: FakeElement) => {
            template.parentElement?.replaceChildren(...fragment.children);
        }
    });

    template.cloneNode = function (this: FakeElement, deep?: boolean): FakeElement {
        const copy = withAttributesList(cloneContent.call(this, false));
        const copiedContent = deep ? wrappedContent.cloneNode(true) : withAttributesList(fakeDocument.createDocumentFragment());

        return attachTemplateContent(copy, copiedContent);
    };

    return template;
}

function clonePreservingTemplates(element: FakeElement): FakeElement {
    const maybeTemplate = element as FakeElement & { content?: FakeElement };

    if (element.localName === "template" && maybeTemplate.content !== undefined)
        return element.cloneNode(true);

    const copy = withAttributesList(FakeElement.prototype.cloneNode.call(element, false));

    for (const child of element.children)
        copy.append(clonePreservingTemplates(child));

    return copy;
}

function makeTemplate(attributes: Readonly<Record<string, string>>, ...children: FakeElement[]): FakeElement {
    const template = withAttributesList(FakeElement.of("", attributes, "template"));
    const fragment = withAttributesList(fakeDocument.createDocumentFragment());

    for (const child of children)
        fragment.append(withAttributesList(child));

    return attachTemplateContent(template, fragment);
}

test("lazy dialog populates nested Relative Options, Params, and collection sinks sent in the same frame as first open", () => {
    const optionItem = FakeElement.of("ui-select__option", { "data-ui-id": String(OptionEntryId), "data-ui-pc": "2" });
    const optionsSelect = FakeElement.of("ui-select", { "data-ui-id": String(OptionsSelectId), "data-ui-pc": "1" }).append(
        makeTemplate({ "data-ui-template": "default" }, optionItem),
        FakeElement.of("ui-select__options", { "data-ui-items-host": "" })
    );

    const paramItem = FakeElement.of("ui-param", { "data-ui-id": String(ParamEntryId), "data-ui-pc": "2" });
    const paramsList = FakeElement.of("ui-items-view", { "data-ui-id": String(ParamsListId), "data-ui-pc": "1" }).append(
        makeTemplate({ "data-ui-template": "default" }, paramItem),
        FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" })
    );

    const chartSink = FakeElement.of("ui-chart", {
        "data-ui-id": String(ChartSinkId),
        "data-ui-pc": "1",
        "data-ui-collection-sink": "chart"
    });

    const outerRow = FakeElement.of("ui-row", { "data-ui-id": String(OuterRowId), "data-ui-pc": "1" }).append(
        optionsSelect,
        paramsList,
        chartSink
    );
    const outerHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" });
    const outerList = FakeElement.of("ui-items-view", { "data-ui-id": String(OuterListId) }).append(
        makeTemplate({ "data-ui-template": "default" }, outerRow),
        outerHost
    );

    const dialogTemplate = makeTemplate({ "data-ui-dialog-template": "" }, outerList) as FakeElement & { content: FakeElement };
    const surface = withAttributesList(FakeElement.of("ui-dialog__surface")).append(dialogTemplate);
    const dialog = withAttributesList(FakeElement.of("ui-dialog", { "data-ui-dialog": "edit", hidden: "" })).append(surface);
    const page = withAttributesList(FakeElement.of("page")).append(dialog);

    fakeDocument.body.replaceChildren(page);

    const dom = new DomRegistry(real<ParentNode>(page));
    const templates = new ItemsTemplateRegistry(dom);
    const state = new PropertyStateStore();
    const renderer = new ItemsTemplateRenderer(
        real({
            metadata: { items: [], bindings: [] },
            getItemsTemplateMetadata: () => undefined,
            getPropertyDefinition: () => undefined,
            isTranslatable: () => false
        }),
        templates,
        { converters: new ConverterRegistry(), rowDecorators: new RowDecoratorRegistry() },
        new DomOperationRegistry(),
        state
    );
    const sinks = new CollectionSinkRegistry();
    const sinkDelivered: { readonly keys: readonly unknown[]; readonly items: readonly unknown[] }[] = [];

    sinks.register({
        kind: "chart",
        handler: change => sinkDelivered.push({ keys: change.dynamicParameters, items: change.items.map(entry => entry.item) })
    });

    const metadata = {
        metadata: { items: [], bindings: [] },
        getItemValues: () => [],
        getItemsTemplateMetadata: () => undefined,
        getItemsFilterSortMetadata: () => undefined,
        getBindingById: () => undefined,
        getBindingByComponentAndPropertyId: () => undefined,
        getBindingByComponentAndPropertyName: () => undefined,
        getPropertyDefinition: () => undefined,
        isTranslatable: () => false,
        hasComponentBindings: () => false
    };

    const processor = new UpdateProcessor(
        real(metadata),
        real({ addValueChangeHandler: () => undefined, replayComponents: () => undefined }),
        state,
        renderer,
        templates,
        dom,
        real({ sync: () => undefined, remove: () => undefined }),
        sinks,
        real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
    );

    const warnings: unknown[][] = [];
    const originalWarn = console.warn;
    setLogLevel("warn");
    console.warn = (...parameters: unknown[]) => {
        warnings.push(parameters);
    };

    try {
        const refill = (id: number, dynamicParameters: readonly unknown[], items: readonly { readonly key: string; readonly item: unknown }[]): ServerUIUpdate[] => [
            { kind: "CollectionChange", action: "Reset", component: { id, dynamicParameters: [...dynamicParameters] }, items: [] },
            {
                kind: "CollectionChange",
                action: "Insert",
                component: { id, dynamicParameters: [...dynamicParameters] },
                items: items.map((entry, index) => ({ key: entry.key, index, item: entry.item }))
            }
        ];

        processor.applyChangeSet({
            updates: [
                ...refill(OuterListId, [], [{ key: "rowA", item: { name: "A" } }, { key: "rowB", item: { name: "B" } }]),
                ...refill(OptionsSelectId, ["rowA"], [{ key: "opt1", item: { label: "One" } }, { key: "opt2", item: { label: "Two" } }]),
                ...refill(OptionsSelectId, ["rowB"], [{ key: "opt3", item: { label: "Three" } }]),
                ...refill(ParamsListId, ["rowA"], [{ key: "p1", item: { k: "temp" } }, { key: "p2", item: { k: "topP" } }]),
                ...refill(ChartSinkId, ["rowA"], [{ key: "0", item: { y: 12 } }])
            ]
        });

        assert.equal(warnings.length, 0, `unexpected warnings before mount: ${JSON.stringify(warnings)}`);
        assert.equal(sinkDelivered.length, 0);

        // Simulate `OpenDialogEffect` mounting the deferred `<template data-ui-dialog-template>` in the same response frame.
        dialog.removeAttribute("hidden");
        assert.equal(mountDeferredSurface(real(surface), real(page), () => processor.mountDialogSurface(real(surface))), true);

        assert.equal(warnings.length, 0, `unexpected warnings during mount: ${JSON.stringify(warnings)}`);

        const renderedRows = outerHost.querySelectorAll(`[data-ui-id="${OuterRowId}"]`);
        assert.equal(renderedRows.length, 2);
        assert.equal(renderedRows[0].getAttribute("data-ui-key"), "rowA");
        assert.equal(renderedRows[1].getAttribute("data-ui-key"), "rowB");

        const rowAOptions = renderedRows[0].querySelectorAll(`[data-ui-id="${OptionEntryId}"]`);
        const rowBOptions = renderedRows[1].querySelectorAll(`[data-ui-id="${OptionEntryId}"]`);
        assert.deepEqual(rowAOptions.map(el => el.getAttribute("data-ui-key")), ["opt1", "opt2"]);
        assert.deepEqual(rowBOptions.map(el => el.getAttribute("data-ui-key")), ["opt3"]);

        const rowAParams = renderedRows[0].querySelectorAll(`[data-ui-id="${ParamEntryId}"]`);
        const rowBParams = renderedRows[1].querySelectorAll(`[data-ui-id="${ParamEntryId}"]`);
        assert.deepEqual(rowAParams.map(el => el.getAttribute("data-ui-key")), ["p1", "p2"]);
        assert.equal(rowBParams.length, 0);

        assert.deepEqual(sinkDelivered, [
            { keys: ["rowA"], items: [] },
            { keys: ["rowA"], items: [{ y: 12 }] }
        ]);

        // Once the top-level dialog is mounted, temporary held dialog buffers are drained rather than retained forever.
        const lingeringHeld: number[] = [];
        processor.forEachHeldRow(componentId => lingeringHeld.push(componentId));
        assert.deepEqual(lingeringHeld, []);

        // Subsequent live updates while the dialog is open apply directly to the mounted row hosts.
        processor.applyChangeSet({
            updates: refill(ParamsListId, ["rowB"], [{ key: "p3", item: { k: "seed" } }])
        });

        assert.equal(warnings.length, 0);
        assert.deepEqual(renderedRows[1].querySelectorAll(`[data-ui-id="${ParamEntryId}"]`).map(el => el.getAttribute("data-ui-key")), ["p3"]);
    }
    finally {
        console.warn = originalWarn;
    }
});
