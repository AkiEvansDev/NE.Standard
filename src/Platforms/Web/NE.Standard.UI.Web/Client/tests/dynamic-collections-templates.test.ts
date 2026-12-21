// End-to-end regression suite for dynamic collections, nested `UIBindingScope.Relative` item templates, deferred `<template>` surfaces
// (drawers, dialogs, per-row flyouts, tabs), row reconciliation (`reconcileHostRows`), causal value/refill ordering while closed, and
// virtualized outer lists holding per-row nested collections.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, fakeDocument, installFakeDom, real } from "./fake-dom.ts";
import type { ItemsVirtualizationEngineOptions } from "../src/items/items-virtualization-engine.ts";
import type { ServerChangeSet, ServerUIUpdate, WebDomOperation, WebRenderBindingMetadata, WebRenderPropertyDefinitionMetadata } from "../src/metadata/metadata-index.ts";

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
    window: {
        addEventListener: () => undefined,
        innerWidth: 1024,
        innerHeight: 800,
        setTimeout: () => 0,
        clearTimeout: () => undefined,
        requestAnimationFrame: () => 0
    },
    getComputedStyle: () => ({ rowGap: "0px", columnGap: "0px", paddingTop: "0px", paddingLeft: "0px", paddingRight: "0px" }),
    MutationObserver: class {
        public observe(): void {
        }
    }
});

const baseCreateElement = fakeDocument.createElement.bind(fakeDocument);
Object.assign(fakeDocument, {
    createTreeWalker,
    createElement: (tagName: string): FakeElement => withAttributesList(baseCreateElement(tagName))
});

const { mountDeferredSurface } = await import("../src/interactions/deferred-surface.ts");
const { AddressResolver } = await import("../src/addressing/address-resolver.ts");
const { DomRegistry } = await import("../src/addressing/dom-registry.ts");
const { ConverterRegistry } = await import("../src/extensions/converters.ts");
const { RowDecoratorRegistry } = await import("../src/items/row-decorators.ts");
const { DomOperationRegistry } = await import("../src/updates/dom-operation-registry.ts");
const { ItemsTemplateRegistry } = await import("../src/items/items-template-registry.ts");
const { ItemsTemplateRenderer } = await import("../src/items/items-template-renderer.ts");
const { ItemsVirtualizationEngine } = await import("../src/items/items-virtualization-engine.ts");
const { PropertyPatchEngine } = await import("../src/updates/property-patch-engine.ts");
const { PropertyStateStore } = await import("../src/state/property-state-store.ts");
const { CollectionSinkRegistry } = await import("../src/updates/collection-sinks.ts");
const { RowMenus } = await import("../src/items/row-menus.ts");
const { UpdateProcessor } = await import("../src/updates/update-processor.ts");
const { setLogLevel } = await import("../src/metadata/logger.ts");

const OuterListId = 10;
const OuterRowId = 12;
const RowTitleId = 14;
const RowStatusId = 16;
const TagsListId = 20;
const TagBadgeId = 22;
const FlyoutListId = 30;
const FlyoutEntryId = 32;
const RowMenuId = 40;
const RowMenuEntryId = 42;
const ChartSinkId = 50;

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
        after: (other: FakeElement) => {
            template.parent?.insertBefore(other, template.nextElementSibling);
        },
        replaceWith: (fragment: FakeElement) => {
            const parent = template.parent;

            for (const child of [...fragment.children])
                parent?.insertBefore(child, template);

            fragment.children.length = 0;
            template.remove();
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

function refill(id: number, dynamicParameters: readonly unknown[], items: readonly { readonly key: string; readonly item: unknown }[]): ServerUIUpdate[] {
    return [
        { kind: "CollectionChange", action: "Reset", component: { id, dynamicParameters: [...dynamicParameters] }, items: [] },
        ...(items.length === 0
            ? []
            : [{
                kind: "CollectionChange" as const,
                action: "Insert" as const,
                component: { id, dynamicParameters: [...dynamicParameters] },
                items: items.map((entry, index) => ({ key: entry.key, index, item: entry.item }))
            }])
    ];
}

function buildTextMetadata(bindings: readonly WebRenderBindingMetadata[]): {
    readonly metadata: ReturnType<typeof createMetadata>;
    readonly operations: InstanceType<typeof DomOperationRegistry>;
} {
    const textOperation: WebDomOperation = { kind: "Text", target: null, name: null, converter: null, optional: false };
    const titleDef: WebRenderPropertyDefinitionMetadata = { propertyId: "Title", componentTypeKey: "standard.text", propertyName: "Title", operations: [textOperation] };
    const statusDef: WebRenderPropertyDefinitionMetadata = { propertyId: "Status", componentTypeKey: "standard.text", propertyName: "Status", operations: [textOperation] };

    return {
        metadata: createMetadata(bindings, [titleDef, statusDef]),
        operations: new DomOperationRegistry()
    };
}

function withText(element: FakeElement, text: string): FakeElement {
    if (text.length > 0)
        element.textContent = text;

    return element;
}

function createMetadata(bindings: readonly WebRenderBindingMetadata[] = [], properties: readonly WebRenderPropertyDefinitionMetadata[] = []) {
    const byId = new Map<number, WebRenderBindingMetadata>();
    const byComponentAndPropId = new Map<string, WebRenderBindingMetadata>();
    const byComponentAndPropName = new Map<string, WebRenderBindingMetadata>();
    const defsById = new Map<string, WebRenderPropertyDefinitionMetadata>(properties.map(def => [def.propertyId, def]));

    for (const binding of bindings) {
        const bindingId = Number(binding.bindingId);
        const componentId = Number(binding.componentId);
        byId.set(bindingId, binding);
        byComponentAndPropId.set(`${componentId}:${binding.propertyId}`, binding);
        const propName = defsById.get(binding.propertyId)?.propertyName ?? binding.propertyId;
        byComponentAndPropName.set(`${componentId}:${propName}`, binding);
    }

    return {
        metadata: { items: [], bindings: [...bindings], itemsFilterSort: [] },
        getItemValues: () => [],
        getItemsTemplateMetadata: (componentId: number) => componentId === OuterListId || componentId === TagsListId || componentId === FlyoutListId
            ? { componentId, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item", itemWrapperRole: null }
            : undefined,
        getItemsFilterSortMetadata: () => undefined,
        getBindingById: (id: number) => byId.get(id),
        getBindingByComponentAndPropertyId: (componentId: number, propertyId: string) => byComponentAndPropId.get(`${componentId}:${propertyId}`),
        getBindingByComponentAndPropertyName: (componentId: number, propertyName: string) => byComponentAndPropName.get(`${componentId}:${propertyName}`),
        getPropertyDefinition: (propertyId: string) => defsById.get(propertyId),
        isTranslatable: () => false,
        hasComponentBindings: (componentId: number) => bindings.some(binding => Number(binding.componentId) === componentId)
    };
}

function buildCardDrawerScene() {
    const titleBinding: WebRenderBindingMetadata = {
        bindingId: 1,
        componentId: RowTitleId,
        propertyId: "Title",
        mode: "OneWay",
        itemTemplate: "Cards[].Name",
        itemTemplateParameters: [{ kind: "Dynamic", componentId: OuterRowId, value: null }]
    };
    const tagBinding: WebRenderBindingMetadata = {
        bindingId: 2,
        componentId: TagBadgeId,
        propertyId: "Title",
        mode: "OneWay",
        itemTemplate: "Cards[].Tags[].Text",
        itemTemplateParameters: [
            { kind: "Dynamic", componentId: OuterRowId, value: null },
            { kind: "Dynamic", componentId: TagBadgeId, value: null }
        ]
    };
    const statusBinding: WebRenderBindingMetadata = {
        bindingId: 3,
        componentId: RowStatusId,
        propertyId: "Status",
        mode: "OneWay",
        optional: true,
        itemTemplate: "Cards[].Status",
        itemTemplateParameters: [{ kind: "Dynamic", componentId: OuterRowId, value: null }]
    };

    const makeTagTemplateBadge = (): FakeElement =>
        FakeElement.of("ui-badge", { "data-ui-id": String(TagBadgeId), "data-ui-pc": "2", "data-ui-bind-title": "2" });

    const makeRenderedTag = (key: string, text: string): FakeElement =>
        FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(
            withText(FakeElement.of("ui-badge", { "data-ui-id": String(TagBadgeId), "data-ui-pc": "2", "data-ui-bind-title": "2" }, "div"), text)
        );

    const makeTagsView = (renderedTags: FakeElement[] = []): FakeElement =>
        FakeElement.of("ui-items-view", { "data-ui-id": String(TagsListId), "data-ui-pc": "1" }).append(
            makeTemplate({ "data-ui-template": "default" }, makeTagTemplateBadge()),
            FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(...renderedTags)
        );

    const makeRowBody = (nameText = "", statusText = "", renderedTags: FakeElement[] = []): FakeElement =>
        FakeElement.of("ui-row", { "data-ui-id": String(OuterRowId), "data-ui-pc": "1" }).append(
            withText(FakeElement.of("ui-text", { "data-ui-id": String(RowTitleId), "data-ui-pc": "1", "data-ui-bind-title": "1" }, "span"), nameText),
            withText(FakeElement.of("ui-status", { "data-ui-id": String(RowStatusId), "data-ui-pc": "1", "data-ui-bind-status": "3" }, "span"), statusText),
            makeTagsView(renderedTags),
            FakeElement.of("ui-chart", { "data-ui-id": String(ChartSinkId), "data-ui-pc": "1", "data-ui-collection-sink": "chart" })
        );

    const ssrTagA1 = makeRenderedTag("t1", "fantasy");
    const ssrTagA2 = makeRenderedTag("t2", "healer");
    const ssrTagB1 = makeRenderedTag("t3", "sci-fi");
    const ssrRowA = FakeElement.of("ui-items-view__item", { "data-ui-key": "rowA" }).append(makeRowBody("Maya", "", [ssrTagA1, ssrTagA2]));
    const ssrRowB = FakeElement.of("ui-items-view__item", { "data-ui-key": "rowB" }).append(makeRowBody("Hana", "", [ssrTagB1]));

    const outerHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(ssrRowA, ssrRowB);
    const outerList = FakeElement.of("ui-items-view", { "data-ui-id": String(OuterListId) }).append(
        makeTemplate({ "data-ui-template": "default" }, makeRowBody()),
        outerHost
    );

    const drawerTemplate = makeTemplate({ "data-ui-drawer-template": "" }, outerList);
    const drawerSurface = withAttributesList(FakeElement.of("ui-drawer__surface")).append(drawerTemplate);
    const drawer = withAttributesList(FakeElement.of("ui-drawer", { "data-ui-drawer": "chats-panel" })).append(drawerSurface);
    const page = withAttributesList(FakeElement.of("page")).append(drawer);

    fakeDocument.body.replaceChildren(page);

    const { metadata, operations } = buildTextMetadata([titleBinding, tagBinding, statusBinding]);
    const dom = new DomRegistry(real<ParentNode>(page));
    const templates = new ItemsTemplateRegistry(dom);
    const state = new PropertyStateStore();
    const converters = new ConverterRegistry();
    const renderer = new ItemsTemplateRenderer(
        real(metadata),
        templates,
        { converters, rowDecorators: new RowDecoratorRegistry() },
        operations,
        state
    );
    const addressResolver = new AddressResolver(dom, real(metadata));
    const patchEngine = new PropertyPatchEngine(addressResolver, operations, { converters }, state);
    const sinks = new CollectionSinkRegistry();
    const sinkDelivered: { readonly keys: readonly unknown[]; readonly items: readonly unknown[] }[] = [];

    sinks.register({
        kind: "chart",
        handler: change => sinkDelivered.push({ keys: change.dynamicParameters, items: change.items.map(entry => entry.item) })
    });

    const processor = new UpdateProcessor(
        real(metadata),
        patchEngine,
        state,
        renderer,
        templates,
        dom,
        real({ sync: () => undefined, remove: () => undefined }),
        sinks,
        real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
    );

    const hydrationChanges: ServerChangeSet = {
        updates: [
            ...refill(OuterListId, [], [
                { key: "rowA", item: { id: "rowA", name: "Maya" } },
                { key: "rowB", item: { id: "rowB", name: "Hana" } }
            ]),
            ...refill(TagsListId, ["rowA"], [
                { key: "t1", item: { id: "t1", text: "fantasy" } },
                { key: "t2", item: { id: "t2", text: "healer" } }
            ]),
            ...refill(TagsListId, ["rowB"], [
                { key: "t3", item: { id: "t3", text: "sci-fi" } }
            ])
        ]
    };

    return {
        page,
        drawerSurface,
        outerHost,
        ssrRowA,
        ssrRowB,
        ssrTagA1,
        ssrTagA2,
        ssrTagB1,
        processor,
        sinkDelivered,
        hydrationChanges
    };
}

function captureWarnings<T>(run: (warnings: unknown[][]) => T): T {
    const warnings: unknown[][] = [];
    const originalWarn = console.warn;
    setLogLevel("warn");
    console.warn = (...parameters: unknown[]) => {
        warnings.push(parameters);
    };

    try {
        return run(warnings);
    }
    finally {
        console.warn = originalWarn;
    }
}

test("deferred drawer SSR hydration registers item scopes inside <template> and preserves unchanged SSR outer and nested tag rows on open", () => {
    captureWarnings(warnings => {
        const scene = buildCardDrawerScene();

        scene.processor.registerServerRenderedItems(scene.hydrationChanges);
        scene.processor.applyChangeSet(scene.hydrationChanges);

        assert.equal(warnings.length, 0, `unexpected warnings during hydration: ${JSON.stringify(warnings)}`);

        assert.equal(
            mountDeferredSurface(real(scene.drawerSurface), real(scene.page), () => scene.processor.mountDialogSurface(real(scene.drawerSurface))),
            true
        );

        assert.equal(warnings.length, 0, `unexpected warnings during mount: ${JSON.stringify(warnings)}`);

        const outerRows = scene.outerHost.children.filter(el => el.getAttribute("data-ui-key") !== null);
        assert.equal(outerRows.length, 2);
        assert.equal(outerRows[0], scene.ssrRowA, "unchanged SSR rowA must stay in place rather than being torn down and re-cloned");
        assert.equal(outerRows[1], scene.ssrRowB, "unchanged SSR rowB must stay in place rather than being torn down and re-cloned");

        const rowATags = outerRows[0].querySelectorAll(`[data-ui-id="${TagBadgeId}"]`);
        const rowBTags = outerRows[1].querySelectorAll(`[data-ui-id="${TagBadgeId}"]`);
        assert.deepEqual(rowATags.map(el => el.textContent), ["fantasy", "healer"]);
        assert.deepEqual(rowBTags.map(el => el.textContent), ["sci-fi"]);
        assert.equal(rowATags[0].parentElement, scene.ssrTagA1);
        assert.equal(rowATags[1].parentElement, scene.ssrTagA2);
        assert.equal(rowBTags[0].parentElement, scene.ssrTagB1);

        const lingeringHeld: number[] = [];
        scene.processor.forEachHeldRow(componentId => lingeringHeld.push(componentId));
        assert.deepEqual(lingeringHeld, []);
    });
});

test("deferred drawer redrawing surviving outer rows on open retains held nested Relative tags and sinks while purging removed rows", () => {
    captureWarnings(warnings => {
        const scene = buildCardDrawerScene();

        scene.processor.registerServerRenderedItems(scene.hydrationChanges);
        scene.processor.applyChangeSet(scene.hydrationChanges);

        // Background refresh while the drawer is still closed: rowA changes Name, rowB is removed, rowC is added.
        scene.processor.applyChangeSet({
            updates: [
                ...refill(OuterListId, [], [
                    { key: "rowA", item: { id: "rowA", name: "Maya Updated" } },
                    { key: "rowC", item: { id: "rowC", name: "Aria" } }
                ]),
                ...refill(TagsListId, ["rowA"], [
                    { key: "t1", item: { id: "t1", text: "fantasy" } },
                    { key: "t4", item: { id: "t4", text: "featured" } }
                ]),
                ...refill(TagsListId, ["rowC"], [
                    { key: "t5", item: { id: "t5", text: "lore" } }
                ]),
                ...refill(ChartSinkId, ["rowA"], [{ key: "0", item: { y: 8 } }]),
                ...refill(ChartSinkId, ["rowB"], [{ key: "0", item: { y: 99 } }])
            ]
        });

        // Second background refill drops rowB before mount (after rowB had sink data buffered above): rowB's sink and tag state must purge.
        scene.processor.applyChangeSet({
            updates: [
                ...refill(OuterListId, [], [
                    { key: "rowA", item: { id: "rowA", name: "Maya Updated" } },
                    { key: "rowC", item: { id: "rowC", name: "Aria" } }
                ])
            ]
        });

        assert.equal(warnings.length, 0, `unexpected warnings before mount: ${JSON.stringify(warnings)}`);

        assert.equal(
            mountDeferredSurface(real(scene.drawerSurface), real(scene.page), () => scene.processor.mountDialogSurface(real(scene.drawerSurface))),
            true
        );

        assert.equal(warnings.length, 0, `unexpected warnings during mount: ${JSON.stringify(warnings)}`);

        const outerRows = scene.outerHost.children.filter(el => el.getAttribute("data-ui-key") !== null);
        assert.deepEqual(outerRows.map(el => el.getAttribute("data-ui-key")), ["rowA", "rowC"]);
        assert.notEqual(outerRows[0], scene.ssrRowA, "changed rowA must be redrawn");

        assert.equal(outerRows[0].querySelector(`[data-ui-id="${RowTitleId}"]`)?.textContent, "Maya Updated");
        assert.equal(outerRows[1].querySelector(`[data-ui-id="${RowTitleId}"]`)?.textContent, "Aria");

        const rowATags = outerRows[0].querySelectorAll(`[data-ui-id="${TagBadgeId}"]`);
        const rowCTags = outerRows[1].querySelectorAll(`[data-ui-id="${TagBadgeId}"]`);
        assert.deepEqual(rowATags.map(el => el.textContent), ["fantasy", "featured"]);
        assert.deepEqual(rowCTags.map(el => el.textContent), ["lore"]);

        assert.deepEqual(scene.sinkDelivered, [
            { keys: ["rowA"], items: [] },
            { keys: ["rowA"], items: [{ y: 8 }] }
        ]);

        const lingeringHeld: number[] = [];
        scene.processor.forEachHeldRow(componentId => lingeringHeld.push(componentId));
        assert.deepEqual(lingeringHeld, []);
    });
});

test("closed surface preserves causal ordering between Value updates and Refill updates arriving before first open", () => {
    captureWarnings(warnings => {
        const scene = buildCardDrawerScene();

        scene.processor.registerServerRenderedItems(scene.hydrationChanges);
        scene.processor.applyChangeSet(scene.hydrationChanges);

        // T1: early Value updates on rowA before T2 Refill.
        scene.processor.applyChangeSet({
            updates: [
                { kind: "Value", address: { component: { id: RowTitleId, dynamicParameters: ["rowA"] }, property: "Title" }, value: "Stale Title" },
                { kind: "Value", address: { component: { id: RowStatusId, dynamicParameters: ["rowA"] }, property: "Status" }, value: "Stale Status" }
            ]
        });

        // T2: Refill replaces rowA with fresh Name ("Maya v2"), superseding T1's state.
        scene.processor.applyChangeSet({
            updates: [
                ...refill(OuterListId, [], [
                    { key: "rowA", item: { id: "rowA", name: "Maya v2" } }
                ]),
                ...refill(TagsListId, ["rowA"], [
                    { key: "t1", item: { id: "t1", text: "fantasy" } }
                ])
            ]
        });

        // T3: Post-refill Value updates arrive while still closed — must survive rowA's redraw on mount!
        scene.processor.applyChangeSet({
            updates: [
                { kind: "Value", address: { component: { id: RowTitleId, dynamicParameters: ["rowA"] }, property: "Title" }, value: "Maya v3" },
                { kind: "Value", address: { component: { id: RowStatusId, dynamicParameters: ["rowA"] }, property: "Status" }, value: "Online" }
            ]
        });

        assert.equal(
            mountDeferredSurface(real(scene.drawerSurface), real(scene.page), () => scene.processor.mountDialogSurface(real(scene.drawerSurface))),
            true
        );

        assert.equal(warnings.length, 0, `unexpected warnings: ${JSON.stringify(warnings)}`);

        const rowA = scene.outerHost.children.find(el => el.getAttribute("data-ui-key") === "rowA")!;
        assert.equal(rowA.querySelector(`[data-ui-id="${RowTitleId}"]`)?.textContent, "Maya v3");
        assert.equal(rowA.querySelector(`[data-ui-id="${RowStatusId}"]`)?.textContent, "Online");
        assert.deepEqual(rowA.querySelectorAll(`[data-ui-id="${TagBadgeId}"]`).map(el => el.textContent), ["fantasy"]);
    });
});

test("live outer list refill redrawing a surviving row keeps its held lazy row menu and unopened per-row flyout collections and sinks", () => {
    captureWarnings(warnings => {
        const makeFlyoutTemplate = (): FakeElement =>
            makeTemplate(
                { "data-ui-flyout-template": "" },
                FakeElement.of("ui-items-view", { "data-ui-id": String(FlyoutListId), "data-ui-pc": "1" }).append(
                    makeTemplate({ "data-ui-template": "default" }, FakeElement.of("ui-flyout-entry", { "data-ui-id": String(FlyoutEntryId), "data-ui-pc": "2" })),
                    FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" })
                ),
                FakeElement.of("ui-chart", { "data-ui-id": String(ChartSinkId), "data-ui-pc": "1", "data-ui-collection-sink": "chart" })
            );

        const makeMenuTemplate = (): FakeElement =>
            makeTemplate(
                { "data-ui-context-menu-template": String(OuterRowId) },
                FakeElement.of("ui-context-menu", { "data-ui-context-menu": "" }).append(
                    FakeElement.of("ui-menu", { "data-ui-id": String(RowMenuId), "data-ui-pc": "1" }).append(
                        makeTemplate({ "data-ui-template": "default" }, FakeElement.of("ui-menu-item", { "data-ui-id": String(RowMenuEntryId), "data-ui-pc": "2" })),
                        FakeElement.of("ui-menu__host", { "data-ui-items-host": "" })
                    )
                )
            );

        const rowTemplateBody = FakeElement.of("ui-row", {
            "data-ui-id": String(OuterRowId),
            "data-ui-pc": "1",
            "data-ui-context-menu-owner": "",
            "data-ui-context-menu-later": ""
        }).append(
            FakeElement.of("ui-flyout__content").append(makeFlyoutTemplate()),
            makeMenuTemplate()
        );

        const outerHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" });
        const outerList = FakeElement.of("ui-items-view", { "data-ui-id": String(OuterListId) }).append(
            makeTemplate({ "data-ui-template": "default" }, rowTemplateBody),
            outerHost
        );
        const page = withAttributesList(FakeElement.of("page")).append(outerList);
        fakeDocument.body.replaceChildren(page);

        const metadata = createMetadata();
        const dom = new DomRegistry(real<ParentNode>(page));
        const templates = new ItemsTemplateRegistry(dom);
        const state = new PropertyStateStore();
        const renderer = new ItemsTemplateRenderer(
            real(metadata),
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

        let processor!: InstanceType<typeof UpdateProcessor>;
        const rowMenus = new RowMenus({
            root: real<ParentNode>(page),
            render: (template, within) => renderer.renderPart(template, within),
            drawn: menu => processor.fillDrawnPart(menu),
            heldRows: visit => processor.forEachHeldRow(visit)
        });
        rowMenus.scan();

        processor = new UpdateProcessor(
            real(metadata),
            real({ addValueChangeHandler: () => undefined, replayComponents: () => undefined }),
            state,
            renderer,
            templates,
            dom,
            real({ sync: () => undefined, remove: () => undefined }),
            sinks,
            rowMenus
        );

        processor.applyChangeSet({
            updates: [
                ...refill(OuterListId, [], [{ key: "rowA", item: { id: "rowA", v: 1 } }, { key: "rowB", item: { id: "rowB", v: 1 } }]),
                ...refill(RowMenuId, ["rowA"], [{ key: "m1", item: { id: "m1" } }, { key: "m2", item: { id: "m2" } }]),
                ...refill(RowMenuId, ["rowB"], [{ key: "m3", item: { id: "m3" } }]),
                ...refill(FlyoutListId, ["rowA"], [{ key: "f1", item: { id: "f1" } }]),
                ...refill(FlyoutListId, ["rowB"], [{ key: "f2", item: { id: "f2" } }]),
                ...refill(ChartSinkId, ["rowA"], [{ key: "0", item: { y: 10 } }]),
                ...refill(ChartSinkId, ["rowB"], [{ key: "0", item: { y: 20 } }])
            ]
        });

        // Outer list refills without resending nested menu/flyout collections: rowA is redrawn (`v: 2`), rowB is removed.
        processor.applyChangeSet({
            updates: refill(OuterListId, [], [{ key: "rowA", item: { id: "rowA", v: 2 } }])
        });

        assert.equal(warnings.length, 0, `unexpected warnings: ${JSON.stringify(warnings)}`);

        const redrawnRowAWrapper = outerHost.children.find(el => el.getAttribute("data-ui-key") === "rowA")!;
        const redrawnRowAOwner = redrawnRowAWrapper.querySelector(`[data-ui-id="${OuterRowId}"]`)!;

        // 1. Opening redrawn rowA's context menu populates its held menu entries ["m1", "m2"].
        const drawnMenu = rowMenus.draw(real<HTMLElement>(redrawnRowAOwner));
        assert.notEqual(drawnMenu, null);
        assert.deepEqual(
            redrawnRowAOwner.querySelectorAll(`[data-ui-id="${RowMenuEntryId}"]`).map(el => el.getAttribute("data-ui-key")),
            ["m1", "m2"]
        );

        // 2. Opening redrawn rowA's deferred flyout populates its held flyout list ["f1"] and sink [{ y: 10 }].
        const flyoutSurface = redrawnRowAOwner.querySelector(".ui-flyout__content")!;
        assert.equal(mountDeferredSurface(real(flyoutSurface), real(page), () => processor.mountDialogSurface(real(flyoutSurface))), true);
        assert.deepEqual(
            flyoutSurface.querySelectorAll(`[data-ui-id="${FlyoutEntryId}"]`).map(el => el.closest("[data-ui-key]")?.getAttribute("data-ui-key")),
            ["f1"]
        );
        assert.deepEqual(sinkDelivered, [
            { keys: ["rowA"], items: [] },
            { keys: ["rowA"], items: [{ y: 10 }] }
        ]);

        // 3. Removed rowB's held menu and flyout rows were purged.
        const heldKeys: string[] = [];
        processor.forEachHeldRow((componentId, row) => heldKeys.push(`${componentId}:${row.key}`));
        assert.deepEqual(heldKeys, [`${RowMenuId}:m1`, `${RowMenuId}:m2`]);
    });
});

test("nested deferred flyout inside an SSR row inside a deferred drawer registers SSR item scopes across fragment boundaries", () => {
    captureWarnings(warnings => {
        const ssrFlyoutEntry = FakeElement.of("ui-items-view__item", { "data-ui-key": "f1" }).append(
            FakeElement.of("ui-flyout-entry", { "data-ui-id": String(FlyoutEntryId), "data-ui-pc": "2" })
        );
        const ssrFlyoutTemplate = makeTemplate(
            { "data-ui-flyout-template": "" },
            FakeElement.of("ui-items-view", { "data-ui-id": String(FlyoutListId), "data-ui-pc": "1" }).append(
                makeTemplate({ "data-ui-template": "default" }, FakeElement.of("ui-flyout-entry", { "data-ui-id": String(FlyoutEntryId), "data-ui-pc": "2" })),
                FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(ssrFlyoutEntry)
            )
        );
        const ssrRowA = FakeElement.of("ui-items-view__item", { "data-ui-key": "rowA" }).append(
            FakeElement.of("ui-row", { "data-ui-id": String(OuterRowId), "data-ui-pc": "1" }).append(
                FakeElement.of("ui-flyout__content").append(ssrFlyoutTemplate)
            )
        );
        const outerHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(ssrRowA);
        const outerList = FakeElement.of("ui-items-view", { "data-ui-id": String(OuterListId) }).append(
            makeTemplate(
                { "data-ui-template": "default" },
                FakeElement.of("ui-row", { "data-ui-id": String(OuterRowId), "data-ui-pc": "1" }).append(
                    FakeElement.of("ui-flyout__content").append(
                        makeTemplate(
                            { "data-ui-flyout-template": "" },
                            FakeElement.of("ui-items-view", { "data-ui-id": String(FlyoutListId), "data-ui-pc": "1" }).append(
                                makeTemplate({ "data-ui-template": "default" }, FakeElement.of("ui-flyout-entry", { "data-ui-id": String(FlyoutEntryId), "data-ui-pc": "2" })),
                                FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" })
                            )
                        )
                    )
                )
            ),
            outerHost
        );

        const drawerSurface = withAttributesList(FakeElement.of("ui-drawer__surface")).append(makeTemplate({ "data-ui-drawer-template": "" }, outerList));
        const page = withAttributesList(FakeElement.of("page")).append(drawerSurface);
        fakeDocument.body.replaceChildren(page);

        const metadata = createMetadata();
        const dom = new DomRegistry(real<ParentNode>(page));
        const templates = new ItemsTemplateRegistry(dom);
        const state = new PropertyStateStore();
        const renderer = new ItemsTemplateRenderer(
            real(metadata),
            templates,
            { converters: new ConverterRegistry(), rowDecorators: new RowDecoratorRegistry() },
            new DomOperationRegistry(),
            state
        );
        const processor = new UpdateProcessor(
            real(metadata),
            real({ addValueChangeHandler: () => undefined, replayComponents: () => undefined }),
            state,
            renderer,
            templates,
            dom,
            real({ sync: () => undefined, remove: () => undefined }),
            new CollectionSinkRegistry(),
            real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
        );

        const hydration: ServerChangeSet = {
            updates: [
                ...refill(OuterListId, [], [{ key: "rowA", item: { id: "rowA" } }]),
                ...refill(FlyoutListId, ["rowA"], [{ key: "f1", item: { id: "f1" } }])
            ]
        };

        processor.registerServerRenderedItems(hydration);
        processor.applyChangeSet(hydration);

        assert.equal(warnings.length, 0, `unexpected warnings on nested deferred hydration: ${JSON.stringify(warnings)}`);

        // Mount outer drawer first; inner per-row flyout stays closed.
        assert.equal(mountDeferredSurface(real(drawerSurface), real(page), () => processor.mountDialogSurface(real(drawerSurface))), true);
        assert.equal(outerHost.children[0], ssrRowA);

        // Mount inner per-row flyout: unchanged ssrFlyoutEntry stays in place without re-cloning.
        const flyoutSurface = ssrRowA.querySelector(".ui-flyout__content")!;
        assert.equal(mountDeferredSurface(real(flyoutSurface), real(page), () => processor.mountDialogSurface(real(flyoutSurface))), true);
        assert.equal(warnings.length, 0, `unexpected warnings on inner flyout mount: ${JSON.stringify(warnings)}`);
        assert.equal(flyoutSurface.querySelector(`[data-ui-key="f1"]`), ssrFlyoutEntry);
    });
});

test("virtualized outer list buffers nested per-row collections for off-screen rows, re-hydrates on scroll, and purges removed rows", async () => {
    await captureWarnings(async warnings => {
        const tagItem = FakeElement.of("ui-badge", { "data-ui-id": String(TagBadgeId), "data-ui-pc": "2" });
        const tagsList = FakeElement.of("ui-items-view", { "data-ui-id": String(TagsListId), "data-ui-pc": "1" }).append(
            makeTemplate({ "data-ui-template": "default" }, tagItem),
            FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" })
        );
        const outerRow = FakeElement.of("ui-row", { "data-ui-id": String(OuterRowId), "data-ui-pc": "1" }).append(tagsList);
        const outerHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
        outerHost.rect = { left: 0, top: 0, width: 300, height: 160 };

        const outerList = FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", { "data-ui-id": String(OuterListId) }).append(
            makeTemplate({ "data-ui-template": "default" }, outerRow),
            outerHost
        );
        const page = withAttributesList(FakeElement.of("page")).append(outerList);
        fakeDocument.body.replaceChildren(page);

        const metadata = createMetadata();
        const dom = new DomRegistry(real<ParentNode>(page));
        const templates = new ItemsTemplateRegistry(dom);
        const state = new PropertyStateStore();
        const renderer = new ItemsTemplateRenderer(
            real(metadata),
            templates,
            { converters: new ConverterRegistry(), rowDecorators: new RowDecoratorRegistry() },
            new DomOperationRegistry(),
            state
        );
        const virtualization = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
            root: page,
            metadata,
            templates,
            renderer,
            state,
            dom
        }));
        const processor = new UpdateProcessor(
            real(metadata),
            real({ addValueChangeHandler: () => undefined, replayComponents: () => undefined }),
            state,
            renderer,
            templates,
            dom,
            virtualization,
            new CollectionSinkRegistry(),
            real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
        );

        const allOuter = Array.from({ length: 40 }, (_, index) => ({ key: `r${index}`, item: { id: `r${index}` } }));
        processor.applyChangeSet({
            updates: [
                ...refill(OuterListId, [], allOuter),
                ...refill(TagsListId, ["r0"], [{ key: "t0", item: { id: "t0" } }]),
                ...refill(TagsListId, ["r36"], [{ key: "t36a", item: { id: "t36a" } }, { key: "t36b", item: { id: "t36b" } }])
            ]
        });

        await Promise.resolve();
        assert.equal(warnings.length, 0, `unexpected warnings for off-screen virtualized nested collections: ${JSON.stringify(warnings)}`);

        // Visible r0 received its tag, while r36 is still virtualized off-screen.
        const r0BeforeScroll = outerHost.children.find(el => el.getAttribute("data-ui-key") === "r0")!;
        assert.deepEqual(r0BeforeScroll.querySelectorAll(`[data-ui-id="${TagBadgeId}"]`).map(el => el.closest("[data-ui-key]")?.getAttribute("data-ui-key")), ["t0"]);
        assert.equal(outerHost.children.some(el => el.getAttribute("data-ui-key") === "r36"), false);

        // Scroll down to r36: cloning r36 hydrates its held nested tags via microtask.
        outerHost.scrollTop = 1120;
        virtualization.sync(real<Element>(outerHost));
        await Promise.resolve();

        const r36Mounted = outerHost.children.find(el => el.getAttribute("data-ui-key") === "r36")!;
        assert.notEqual(r36Mounted, undefined);
        assert.deepEqual(r36Mounted.querySelectorAll(`[data-ui-id="${TagBadgeId}"]`).map(el => el.closest("[data-ui-key]")?.getAttribute("data-ui-key")), ["t36a", "t36b"]);

        // Scroll back to top: unmounted and re-mounted r0 re-hydrates its held tag ["t0"].
        outerHost.scrollTop = 0;
        virtualization.sync(real<Element>(outerHost));
        await Promise.resolve();

        const r0Remounted = outerHost.children.find(el => el.getAttribute("data-ui-key") === "r0")!;
        assert.deepEqual(r0Remounted.querySelectorAll(`[data-ui-id="${TagBadgeId}"]`).map(el => el.closest("[data-ui-key]")?.getAttribute("data-ui-key")), ["t0"]);

        // Refilling the virtualized outer list without r36 purges r36's held nested collection while keeping surviving r0's.
        processor.applyChangeSet({
            updates: refill(OuterListId, [], allOuter.slice(0, 10))
        });

        const remainingHeld: string[] = [];
        processor.forEachHeldRow((componentId, row) => remainingHeld.push(`${componentId}:${row.key}`));
        assert.deepEqual(remainingHeld, [`${TagsListId}:t0`]);
    });
});

test("deferred dialog with composite TableComponent preserves unchanged SSR table rows and hydrates redrawn cell nested collections", () => {
    captureWarnings(warnings => {
        const TableId = 60;
        const Cell0Id = 62;
        const Cell1Id = 64;
        const cellTitleBinding: WebRenderBindingMetadata = {
            bindingId: 10,
            componentId: Cell0Id,
            propertyId: "Title",
            mode: "OneWay",
            itemTemplate: "Rows[].Name",
            itemTemplateParameters: [{ kind: "Dynamic", componentId: Cell0Id, value: null }]
        };
        const tagBinding: WebRenderBindingMetadata = {
            bindingId: 12,
            componentId: TagBadgeId,
            propertyId: "Title",
            mode: "OneWay",
            itemTemplate: "Rows[].Tags[].Text",
            itemTemplateParameters: [
                { kind: "Dynamic", componentId: Cell1Id, value: null },
                { kind: "Dynamic", componentId: TagBadgeId, value: null }
            ]
        };

        const makeCell0 = (text = ""): FakeElement =>
            withText(FakeElement.of("ui-text", { "data-ui-id": String(Cell0Id), "data-ui-pc": "1", "data-ui-bind-title": "10" }, "span"), text);

        const makeCell1 = (tags: FakeElement[] = []): FakeElement =>
            FakeElement.of("ui-cell", { "data-ui-id": String(Cell1Id), "data-ui-pc": "1" }).append(
                FakeElement.of("ui-items-view", { "data-ui-id": String(TagsListId), "data-ui-pc": "1" }).append(
                    makeTemplate({ "data-ui-template": "default" }, FakeElement.of("ui-badge", { "data-ui-id": String(TagBadgeId), "data-ui-pc": "2", "data-ui-bind-title": "12" })),
                    FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(...tags)
                )
            );

        const makeTableRow = (key: string, name: string, tags: FakeElement[]): FakeElement =>
            FakeElement.of("ui-table__row", { "data-ui-key": key }, "tr").append(
                FakeElement.of("ui-table__cell", { "data-ui-key": key }, "td").append(makeCell0(name)),
                FakeElement.of("ui-table__cell", { "data-ui-key": key }, "td").append(makeCell1(tags))
            );

        const ssrTag1 = FakeElement.of("ui-items-view__item", { "data-ui-key": "t1" }).append(
            withText(FakeElement.of("ui-badge", { "data-ui-id": String(TagBadgeId), "data-ui-pc": "2", "data-ui-bind-title": "12" }), "core")
        );
        const ssrRowA = makeTableRow("rowA", "Alpha", [ssrTag1]);
        const ssrRowB = makeTableRow("rowB", "Beta", []);
        const tableHost = FakeElement.of("ui-table__body", { "data-ui-items-host": "" }, "tbody").append(ssrRowA, ssrRowB);
        const table = FakeElement.of("ui-table", { "data-ui-id": String(TableId) }).append(
            makeTemplate({ "data-ui-template": "cell:0" }, makeCell0()),
            makeTemplate({ "data-ui-template": "cell:1" }, makeCell1()),
            tableHost
        );

        const dialogSurface = withAttributesList(FakeElement.of("ui-dialog__surface")).append(makeTemplate({ "data-ui-dialog-template": "" }, table));
        const page = withAttributesList(FakeElement.of("page")).append(dialogSurface);
        fakeDocument.body.replaceChildren(page);

        const { metadata, operations } = buildTextMetadata([cellTitleBinding, tagBinding]);
        const baseGetTemplateMeta = metadata.getItemsTemplateMetadata;
        metadata.getItemsTemplateMetadata = (componentId: number) => {
            if (componentId === TableId) {
                return real({
                    componentId: TableId,
                    composite: {
                        itemElementName: "tr",
                        itemClassName: "ui-table__row",
                        itemRole: "row",
                        hostSlotVariantKey: null,
                        slots: [
                            { variantKey: "cell:0", wrapperElementName: "td", wrapperClassName: "ui-table__cell", wrapperRole: "cell" },
                            { variantKey: "cell:1", wrapperElementName: "td", wrapperClassName: "ui-table__cell", wrapperRole: "cell" }
                        ]
                    }
                });
            }

            return baseGetTemplateMeta(componentId);
        };

        const dom = new DomRegistry(real<ParentNode>(page));
        const templates = new ItemsTemplateRegistry(dom);
        const state = new PropertyStateStore();
        const converters = new ConverterRegistry();
        const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters, rowDecorators: new RowDecoratorRegistry() }, operations, state);
        const patchEngine = new PropertyPatchEngine(new AddressResolver(dom, real(metadata)), operations, { converters }, state);
        const processor = new UpdateProcessor(
            real(metadata),
            patchEngine,
            state,
            renderer,
            templates,
            dom,
            real({ sync: () => undefined, remove: () => undefined }),
            new CollectionSinkRegistry(),
            real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
        );

        const hydration: ServerChangeSet = {
            updates: [
                ...refill(TableId, [], [
                    { key: "rowA", item: { id: "rowA", name: "Alpha" } },
                    { key: "rowB", item: { id: "rowB", name: "Beta" } }
                ]),
                ...refill(TagsListId, ["rowA"], [{ key: "t1", item: { id: "t1", text: "core" } }])
            ]
        };

        processor.registerServerRenderedItems(hydration);
        processor.applyChangeSet(hydration);

        // Update rowB while closed (leaving rowA unchanged): rowA keeps its SSR <tr>, rowB redraws its composite <tr> and gets its new tag!
        processor.applyChangeSet({
            updates: [
                ...refill(TableId, [], [
                    { key: "rowA", item: { id: "rowA", name: "Alpha" } },
                    { key: "rowB", item: { id: "rowB", name: "Beta v2" } }
                ]),
                ...refill(TagsListId, ["rowB"], [{ key: "t2", item: { id: "t2", text: "web" } }])
            ]
        });

        assert.equal(mountDeferredSurface(real(dialogSurface), real(page), () => processor.mountDialogSurface(real(dialogSurface))), true);
        assert.equal(warnings.length, 0, `unexpected warnings on composite table dialog mount: ${JSON.stringify(warnings)}`);

        const rows = tableHost.children.filter(el => el.getAttribute("data-ui-key") !== null);
        assert.equal(rows.length, 2);
        assert.equal(rows[0], ssrRowA, "unchanged SSR composite <tr> must stay in place");
        assert.notEqual(rows[1], ssrRowB, "changed composite <tr> must redraw");
        assert.deepEqual(rows[0].querySelectorAll(`[data-ui-id="${TagBadgeId}"]`).map(el => el.textContent), ["core"]);
        assert.equal(rows[1].querySelector(`[data-ui-id="${Cell0Id}"]`)?.textContent, "Beta v2");
        assert.deepEqual(rows[1].querySelectorAll(`[data-ui-id="${TagBadgeId}"]`).map(el => el.textContent), ["web"]);
    });
});

test("closed surface Value update does not mutate SSR row baseline scope in place across subsequent refills", () => {
    captureWarnings(warnings => {
        const scene = buildCardDrawerScene();

        scene.processor.registerServerRenderedItems(scene.hydrationChanges);
        scene.processor.applyChangeSet(scene.hydrationChanges);

        // T1: Value update arrives while closed; SSR DOM still literally displays "Maya".
        scene.processor.applyChangeSet({
            updates: [
                { kind: "Value", address: { component: { id: RowTitleId, dynamicParameters: ["rowA"] }, property: "Title" }, value: "Maya v2" }
            ]
        });

        // T2: Refill changes another field on rowA, purging pre-refill PropertyStateStore entries on rowA.
        scene.processor.applyChangeSet({
            updates: refill(OuterListId, [], [
                { key: "rowA", item: { id: "rowA", name: "Maya v2", avatar: "v2.png" } },
                { key: "rowB", item: { id: "rowB", name: "Hana" } }
            ])
        });

        // T3: Refill drops `avatar` back out while keeping `name: "Maya v2"`.
        scene.processor.applyChangeSet({
            updates: refill(OuterListId, [], [
                { key: "rowA", item: { id: "rowA", name: "Maya v2" } },
                { key: "rowB", item: { id: "rowB", name: "Hana" } }
            ])
        });

        assert.equal(
            mountDeferredSurface(real(scene.drawerSurface), real(scene.page), () => scene.processor.mountDialogSurface(real(scene.drawerSurface))),
            true
        );
        assert.equal(warnings.length, 0, `unexpected warnings: ${JSON.stringify(warnings)}`);

        const rowA = scene.outerHost.children.find(el => el.getAttribute("data-ui-key") === "rowA")!;
        assert.equal(rowA.querySelector(`[data-ui-id="${RowTitleId}"]`)?.textContent, "Maya v2");
    });
});

test("3-level nested collections in deferred drawer keep SSR grandparent, redraw parent without wiping child pushed state, and apply incremental child ops", () => {
    captureWarnings(warnings => {
        const GrandListId = 110;
        const GrandRowId = 112;
        const ParentListId = 120;
        const ParentRowId = 122;
        const ParentTitleId = 124;
        const ChildListId = 130;
        const ChildRowId = 131;
        const ChildBadgeId = 132;
        const ChildFlagId = 134;

        const parentTitleBinding: WebRenderBindingMetadata = {
            bindingId: 21,
            componentId: ParentTitleId,
            propertyId: "Title",
            mode: "OneWay",
            itemTemplate: "Groups[].Parents[].Title",
            itemTemplateParameters: [
                { kind: "Dynamic", componentId: GrandRowId, value: null },
                { kind: "Dynamic", componentId: ParentRowId, value: null }
            ]
        };
        const childTitleBinding: WebRenderBindingMetadata = {
            bindingId: 22,
            componentId: ChildBadgeId,
            propertyId: "Title",
            mode: "OneWay",
            itemTemplate: "Groups[].Parents[].Children[].Label",
            itemTemplateParameters: [
                { kind: "Dynamic", componentId: GrandRowId, value: null },
                { kind: "Dynamic", componentId: ParentRowId, value: null },
                { kind: "Dynamic", componentId: ChildRowId, value: null }
            ]
        };
        // Non-item-scoped (controller-pushed) property standing inside the 3rd-level child row.
        const childFlagBinding: WebRenderBindingMetadata = {
            bindingId: 23,
            componentId: ChildFlagId,
            propertyId: "Status",
            mode: "OneWay",
            optional: true
        };

        const makeChildRowBody = (label = "", flag = ""): FakeElement =>
            FakeElement.of("ui-child-row", { "data-ui-id": String(ChildRowId), "data-ui-pc": "3" }).append(
                withText(FakeElement.of("ui-badge", { "data-ui-id": String(ChildBadgeId), "data-ui-pc": "3", "data-ui-bind-title": "22" }, "span"), label),
                withText(FakeElement.of("ui-flag", { "data-ui-id": String(ChildFlagId), "data-ui-pc": "3", "data-ui-bind-status": "23" }, "em"), flag)
            );
        const makeRenderedChild = (key: string, label: string): FakeElement =>
            FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(makeChildRowBody(label));

        const makeParentRowBody = (title = "", children: FakeElement[] = []): FakeElement =>
            FakeElement.of("ui-parent-row", { "data-ui-id": String(ParentRowId), "data-ui-pc": "2" }).append(
                withText(FakeElement.of("ui-text", { "data-ui-id": String(ParentTitleId), "data-ui-pc": "2", "data-ui-bind-title": "21" }, "span"), title),
                FakeElement.of("ui-items-view", { "data-ui-id": String(ChildListId), "data-ui-pc": "2" }).append(
                    makeTemplate({ "data-ui-template": "default" }, makeChildRowBody()),
                    FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(...children)
                )
            );
        const makeRenderedParent = (key: string, title: string, children: FakeElement[]): FakeElement =>
            FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(makeParentRowBody(title, children));

        const makeGrandRowBody = (parents: FakeElement[] = []): FakeElement =>
            FakeElement.of("ui-grand-row", { "data-ui-id": String(GrandRowId), "data-ui-pc": "1" }).append(
                FakeElement.of("ui-items-view", { "data-ui-id": String(ParentListId), "data-ui-pc": "1" }).append(
                    makeTemplate({ "data-ui-template": "default" }, makeParentRowBody()),
                    FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(...parents)
                )
            );

        const ssrParent1 = makeRenderedParent("p1", "Parent One", [makeRenderedChild("c1", "alpha"), makeRenderedChild("c2", "beta")]);
        const ssrGrand1 = FakeElement.of("ui-items-view__item", { "data-ui-key": "g1" }).append(makeGrandRowBody([ssrParent1]));
        const grandHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(ssrGrand1);
        const grandList = FakeElement.of("ui-items-view", { "data-ui-id": String(GrandListId) }).append(
            makeTemplate({ "data-ui-template": "default" }, makeGrandRowBody()),
            grandHost
        );

        const drawerSurface = withAttributesList(FakeElement.of("ui-drawer__surface")).append(makeTemplate({ "data-ui-drawer-template": "" }, grandList));
        const page = withAttributesList(FakeElement.of("page")).append(drawerSurface);
        fakeDocument.body.replaceChildren(page);

        const { metadata, operations } = buildTextMetadata([parentTitleBinding, childTitleBinding, childFlagBinding]);
        metadata.getItemsTemplateMetadata = (componentId: number) => [GrandListId, ParentListId, ChildListId].includes(componentId)
            ? { componentId, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item", itemWrapperRole: null }
            : undefined;

        const dom = new DomRegistry(real<ParentNode>(page));
        const templates = new ItemsTemplateRegistry(dom);
        const state = new PropertyStateStore();
        const converters = new ConverterRegistry();
        const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters, rowDecorators: new RowDecoratorRegistry() }, operations, state);
        const patchEngine = new PropertyPatchEngine(new AddressResolver(dom, real(metadata)), operations, { converters }, state);
        const processor = new UpdateProcessor(
            real(metadata),
            patchEngine,
            state,
            renderer,
            templates,
            dom,
            real({ sync: () => undefined, remove: () => undefined }),
            new CollectionSinkRegistry(),
            real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
        );

        const hydration: ServerChangeSet = {
            updates: [
                ...refill(GrandListId, [], [{ key: "g1", item: { id: "g1" } }]),
                ...refill(ParentListId, ["g1"], [{ key: "p1", item: { id: "p1", title: "Parent One" } }]),
                ...refill(ChildListId, ["g1", "p1"], [
                    { key: "c1", item: { id: "c1", label: "alpha" } },
                    { key: "c2", item: { id: "c2", label: "beta" } }
                ])
            ]
        };

        processor.registerServerRenderedItems(hydration);
        processor.applyChangeSet(hydration);

        // Incremental Child updates + pushed Value on Child c1 BEFORE Parent p1 refills while closed.
        processor.applyChangeSet({
            updates: [
                { kind: "CollectionChange", action: "Insert", component: { id: ChildListId, dynamicParameters: ["g1", "p1"] }, items: [{ key: "c3", index: 2, item: { id: "c3", label: "gamma" } }] },
                { kind: "CollectionChange", action: "Remove", component: { id: ChildListId, dynamicParameters: ["g1", "p1"] }, items: [{ key: "c2" }] },
                { kind: "CollectionChange", action: "Move", component: { id: ChildListId, dynamicParameters: ["g1", "p1"] }, moves: [{ key: "c3", newIndex: 0 }] },
                { kind: "Value", address: { component: { id: ChildFlagId, dynamicParameters: ["g1", "p1", "c1"] }, property: "Status" }, value: "Pinned" }
            ]
        });

        // Now Parent p1 refills with updated title (without resending ChildList).
        processor.applyChangeSet({
            updates: refill(ParentListId, ["g1"], [{ key: "p1", item: { id: "p1", title: "Parent One v2" } }])
        });

        assert.equal(mountDeferredSurface(real(drawerSurface), real(page), () => processor.mountDialogSurface(real(drawerSurface))), true);
        assert.equal(warnings.length, 0, `unexpected warnings: ${JSON.stringify(warnings)}`);

        assert.equal(grandHost.children[0], ssrGrand1, "unchanged SSR grandparent row must stay mounted in place");
        const mountedParent = ssrGrand1.querySelector(`[data-ui-key="p1"]`)!;
        assert.notEqual(mountedParent, ssrParent1, "changed parent row must redraw");
        assert.equal(mountedParent.querySelector(`[data-ui-id="${ParentTitleId}"]`)?.textContent, "Parent One v2");

        const childBadges = mountedParent.querySelectorAll(`[data-ui-id="${ChildBadgeId}"]`);
        assert.deepEqual(childBadges.map(el => el.closest("[data-ui-key]")?.getAttribute("data-ui-key")), ["c3", "c1"]);
        assert.equal(mountedParent.querySelector(`[data-ui-key="c1"] [data-ui-id="${ChildFlagId}"]`)?.textContent, "Pinned");
    });
});

test("incremental updates on an already-mounted per-row flyout do not leak or corrupt HeldCollections while sibling rows remain unmounted", () => {
    captureWarnings(warnings => {
        const makeRowWithFlyout = (): FakeElement =>
            FakeElement.of("ui-row", { "data-ui-id": String(OuterRowId), "data-ui-pc": "1" }).append(
                FakeElement.of("ui-flyout__content").append(
                    makeTemplate(
                        { "data-ui-flyout-template": "" },
                        FakeElement.of("ui-items-view", { "data-ui-id": String(FlyoutListId), "data-ui-pc": "1" }).append(
                            makeTemplate({ "data-ui-template": "default" }, FakeElement.of("ui-flyout-entry", { "data-ui-id": String(FlyoutEntryId), "data-ui-pc": "2" })),
                            FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" })
                        )
                    )
                )
            );

        const outerHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" });
        const outerList = FakeElement.of("ui-items-view", { "data-ui-id": String(OuterListId) }).append(
            makeTemplate({ "data-ui-template": "default" }, makeRowWithFlyout()),
            outerHost
        );
        const page = withAttributesList(FakeElement.of("page")).append(outerList);
        fakeDocument.body.replaceChildren(page);

        const metadata = createMetadata();
        const dom = new DomRegistry(real<ParentNode>(page));
        const templates = new ItemsTemplateRegistry(dom);
        const state = new PropertyStateStore();
        const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters: new ConverterRegistry(), rowDecorators: new RowDecoratorRegistry() }, new DomOperationRegistry(), state);
        const processor = new UpdateProcessor(
            real(metadata),
            real({ addValueChangeHandler: () => undefined, replayComponents: () => undefined }),
            state,
            renderer,
            templates,
            dom,
            real({ sync: () => undefined, remove: () => undefined }),
            new CollectionSinkRegistry(),
            real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
        );

        processor.applyChangeSet({
            updates: [
                ...refill(OuterListId, [], [{ key: "rowA", item: { id: "rowA" } }, { key: "rowB", item: { id: "rowB" } }]),
                ...refill(FlyoutListId, ["rowA"], [{ key: "f1", item: { id: "f1" } }]),
                ...refill(FlyoutListId, ["rowB"], [{ key: "f2", item: { id: "f2" } }])
            ]
        });

        // Open rowA's flyout while rowB's flyout stays closed.
        const rowAFlyout = outerHost.querySelector(`[data-ui-key="rowA"] .ui-flyout__content`)!;
        assert.equal(mountDeferredSurface(real(rowAFlyout), real(page), () => processor.mountDialogSurface(real(rowAFlyout))), true);

        // Send incremental Insert to rowA's already-open flyout list.
        processor.applyChangeSet({
            updates: [
                { kind: "CollectionChange", action: "Insert", component: { id: FlyoutListId, dynamicParameters: ["rowA"] }, items: [{ key: "f3", index: 1, item: { id: "f3" } }] }
            ]
        });

        assert.equal(warnings.length, 0, `unexpected warnings: ${JSON.stringify(warnings)}`);
        assert.deepEqual(
            rowAFlyout.querySelectorAll(`[data-ui-id="${FlyoutEntryId}"]`).map(el => el.closest("[data-ui-key]")?.getAttribute("data-ui-key")),
            ["f1", "f3"]
        );

        // Only rowB's unmounted flyout collection should remain in HeldCollections.
        const heldKeys: string[] = [];
        processor.forEachHeldRow((componentId, row) => heldKeys.push(`${componentId}:${row.key}`));
        assert.deepEqual(heldKeys, [`${FlyoutListId}:f2`]);
    });
});

test("switching a row's TemplateKeyProperty variant via refill purges outgoing variant held collections, sinks, and lazy menu chords", () => {
    captureWarnings(warnings => {
        const CompactRowId = 70;
        const variantRichBody = FakeElement.of("ui-row", {
            "data-ui-id": String(OuterRowId),
            "data-ui-pc": "1",
            "data-ui-context-menu-owner": "",
            "data-ui-context-menu-later": ""
        }).append(
            FakeElement.of("ui-items-view", { "data-ui-id": String(TagsListId), "data-ui-pc": "1" }).append(
                makeTemplate({ "data-ui-template": "default" }, FakeElement.of("ui-badge", { "data-ui-id": String(TagBadgeId), "data-ui-pc": "2" })),
                FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" })
            ),
            FakeElement.of("ui-chart", { "data-ui-id": String(ChartSinkId), "data-ui-pc": "1", "data-ui-collection-sink": "chart" }),
            makeTemplate(
                { "data-ui-context-menu-template": String(OuterRowId) },
                FakeElement.of("ui-context-menu", { "data-ui-context-menu": "" }).append(
                    FakeElement.of("ui-menu", { "data-ui-id": String(RowMenuId), "data-ui-pc": "1" }).append(
                        makeTemplate({ "data-ui-template": "default" }, FakeElement.of("ui-menu-item", { "data-ui-id": String(RowMenuEntryId), "data-ui-pc": "2" })),
                        FakeElement.of("ui-menu__host", { "data-ui-items-host": "" })
                    )
                )
            )
        );
        const variantCompactBody = FakeElement.of("ui-compact-row", { "data-ui-id": String(CompactRowId), "data-ui-pc": "1" });

        const outerHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" });
        const outerList = FakeElement.of("ui-items-view", { "data-ui-id": String(OuterListId) }).append(
            makeTemplate({ "data-ui-template": "rich" }, variantRichBody),
            makeTemplate({ "data-ui-template": "compact" }, variantCompactBody),
            outerHost
        );
        const drawerSurface = withAttributesList(FakeElement.of("ui-drawer__surface")).append(makeTemplate({ "data-ui-drawer-template": "" }, outerList));
        const page = withAttributesList(FakeElement.of("page")).append(drawerSurface);
        fakeDocument.body.replaceChildren(page);

        const metadata = createMetadata();
        metadata.getItemsTemplateMetadata = (componentId: number) => {
            if (componentId === OuterListId)
                return real({ componentId, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item", itemWrapperRole: null, templateKeyPropertyName: "Variant", fallbackTemplateKey: "compact" });

            if (componentId === TagsListId)
                return { componentId, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item", itemWrapperRole: null };

            return undefined;
        };

        const dom = new DomRegistry(real<ParentNode>(page));
        const templates = new ItemsTemplateRegistry(dom);
        const state = new PropertyStateStore();
        const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters: new ConverterRegistry(), rowDecorators: new RowDecoratorRegistry() }, new DomOperationRegistry(), state);
        const sinks = new CollectionSinkRegistry();
        const sinkDelivered: unknown[] = [];
        sinks.register({ kind: "chart", handler: change => sinkDelivered.push(change.items) });

        let processor!: InstanceType<typeof UpdateProcessor>;
        const rowMenus = new RowMenus({
            root: real<ParentNode>(page),
            render: (template, within) => renderer.renderPart(template, within),
            drawn: menu => processor.fillDrawnPart(menu),
            heldRows: visit => processor.forEachHeldRow(visit)
        });
        rowMenus.scan();

        processor = new UpdateProcessor(
            real(metadata),
            real({ addValueChangeHandler: () => undefined, replayComponents: () => undefined }),
            state,
            renderer,
            templates,
            dom,
            real({ sync: () => undefined, remove: () => undefined }),
            sinks,
            rowMenus
        );

        processor.applyChangeSet({
            updates: [
                ...refill(OuterListId, [], [{ key: "rowA", item: { id: "rowA", variant: "rich" } }]),
                ...refill(TagsListId, ["rowA"], [{ key: "t1", item: { id: "t1" } }]),
                ...refill(RowMenuId, ["rowA"], [{ key: "m1", item: { id: "m1", shortcut: "Ctrl+D" } }]),
                ...refill(ChartSinkId, ["rowA"], [{ key: "0", item: { y: 42 } }])
            ]
        });
        assert.equal(rowMenus.chords().has("Ctrl+D"), true);

        // Switch rowA to "compact" via Refill while closed (server IsStampedFor sends nothing for unstamped rich children).
        processor.applyChangeSet({
            updates: refill(OuterListId, [], [{ key: "rowA", item: { id: "rowA", variant: "compact" } }])
        });

        assert.equal(rowMenus.chords().has("Ctrl+D"), false, "outgoing variant's bound context-menu chord must be purged");

        assert.equal(mountDeferredSurface(real(drawerSurface), real(page), () => processor.mountDialogSurface(real(drawerSurface))), true);
        assert.equal(warnings.length, 0, `unexpected warnings: ${JSON.stringify(warnings)}`);
        assert.equal(sinkDelivered.length, 0, "outgoing variant's held sink updates must not linger or flush");

        const heldKeys: string[] = [];
        processor.forEachHeldRow((componentId, row) => heldKeys.push(`${componentId}:${row.key}`));
        assert.deepEqual(heldKeys, []);
    });
});

test("ItemsTemplateRegistry and RowMenus distinguish standalone lazy menus, empty templates, nested virtualized row menus, and dual list/row menus", () => {
    const StandaloneBtnId = 200;
    const StandaloneMenuId = 202;
    const EmptyActionId = 204;
    const ListMenuId = 206;
    const InnerVirtualListId = 208;
    const InnerRowOwnerId = 210;
    const InnerRowMenuId = 212;

    const standaloneBtn = FakeElement.of("ui-button", {
        "data-ui-id": String(StandaloneBtnId),
        "data-ui-context-menu-later": ""
    }).append(
        makeTemplate(
            { "data-ui-context-menu-template": String(StandaloneBtnId) },
            FakeElement.of("ui-context-menu", { "data-ui-context-menu": "" }).append(
                FakeElement.of("ui-menu", { "data-ui-id": String(StandaloneMenuId) }).append(
                    FakeElement.of("ui-menu__host", { "data-ui-items-host": "" })
                )
            )
        )
    );

    const innerRow = FakeElement.of("ui-inner-row", {
        "data-ui-id": String(InnerRowOwnerId),
        "data-ui-pc": "2",
        "data-ui-context-menu-later": ""
    }).append(
        makeTemplate(
            { "data-ui-context-menu-template": String(InnerRowOwnerId) },
            FakeElement.of("ui-context-menu", { "data-ui-context-menu": "" }).append(
                FakeElement.of("ui-menu", { "data-ui-id": String(InnerRowMenuId), "data-ui-pc": "2" }).append(
                    FakeElement.of("ui-menu__host", { "data-ui-items-host": "" })
                )
            )
        )
    );

    const outerRow = FakeElement.of("ui-row", {
        "data-ui-id": String(OuterRowId),
        "data-ui-pc": "1",
        "data-ui-context-menu-later": ""
    }).append(
        FakeElement.of("ui-items-view", { "data-ui-id": String(InnerVirtualListId), "data-ui-pc": "1" }).append(
            makeTemplate({ "data-ui-template": "default" }, innerRow),
            FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" })
        ),
        makeTemplate(
            { "data-ui-context-menu-template": String(OuterRowId) },
            FakeElement.of("ui-context-menu", { "data-ui-context-menu": "" }).append(
                FakeElement.of("ui-menu", { "data-ui-id": String(RowMenuId), "data-ui-pc": "1" }).append(
                    FakeElement.of("ui-menu__host", { "data-ui-items-host": "" })
                )
            )
        )
    );

    const outerList = FakeElement.of("ui-items-view", {
        "data-ui-id": String(OuterListId),
        "data-ui-context-menu-later": ""
    }).append(
        makeTemplate({ "data-ui-template": "default" }, outerRow),
        makeTemplate({ "data-ui-empty-template": "" }, FakeElement.of("ui-empty", { "data-ui-id": String(EmptyActionId) })),
        FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }),
        makeTemplate(
            { "data-ui-context-menu-template": String(OuterListId) },
            FakeElement.of("ui-context-menu", { "data-ui-context-menu": "" }).append(
                FakeElement.of("ui-menu", { "data-ui-id": String(ListMenuId) }).append(
                    FakeElement.of("ui-menu__host", { "data-ui-items-host": "" })
                )
            )
        )
    );

    const page = withAttributesList(FakeElement.of("page")).append(standaloneBtn, outerList);
    fakeDocument.body.replaceChildren(page);

    const dom = new DomRegistry(real<ParentNode>(page));
    const templates = new ItemsTemplateRegistry(dom);
    const renderer = new ItemsTemplateRenderer(real(createMetadata()), templates, { converters: new ConverterRegistry(), rowDecorators: new RowDecoratorRegistry() }, new DomOperationRegistry(), new PropertyStateStore());
    const rowMenus = new RowMenus({
        root: real<ParentNode>(page),
        render: (template, within) => renderer.renderPart(template, within),
        drawn: () => undefined,
        heldRows: () => undefined
    });
    rowMenus.scan();

    assert.equal(templates.isTemplateComponent(StandaloneMenuId), false, "standalone button's lazy menu is not an item-template component");
    assert.deepEqual(templates.rowScopesOf(StandaloneMenuId), []);

    assert.equal(templates.isTemplateComponent(EmptyActionId), true, "empty-template component stays template-held");
    assert.deepEqual(templates.rowScopesOf(EmptyActionId), [], "empty template does not open a row scope on its own host");

    assert.deepEqual(templates.rowScopesOf(InnerRowMenuId), [OuterListId, InnerVirtualListId]);
    assert.equal(templates.standsInVirtualizedRows(InnerRowMenuId), true);

    // Drawing OuterList's own context menu must unwrap ListMenuId (10), never stealing OuterRow's (12) or InnerRow's (210) shared menu templates.
    const drawnListMenu = rowMenus.draw(real<HTMLElement>(outerList));
    assert.notEqual(drawnListMenu, null);
    assert.notEqual(drawnListMenu?.querySelector(`[data-ui-id="${ListMenuId}"]`), null);
    assert.equal(drawnListMenu?.querySelector(`[data-ui-id="${RowMenuId}"]`), null);
});

test("pre-paint unwrapped surface with pending deferred module assets buffers hydration sink updates without warning until module loads", async () => {
    await captureWarnings(async warnings => {
        const sinkElement = FakeElement.of("ui-chart", { "data-ui-id": String(ChartSinkId), "data-ui-collection-sink": "async-chart" });
        const tabPage = withAttributesList(FakeElement.of("ui-tabs__page", {
            "data-ui-deferred-assets": JSON.stringify({ js: ["/addons/async-chart.js"] })
        })).append(sinkElement);
        const page = withAttributesList(FakeElement.of("page")).append(tabPage);
        fakeDocument.body.replaceChildren(page);

        const metadata = createMetadata();
        const dom = new DomRegistry(real<ParentNode>(page));
        const templates = new ItemsTemplateRegistry(dom);
        const state = new PropertyStateStore();
        const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters: new ConverterRegistry(), rowDecorators: new RowDecoratorRegistry() }, new DomOperationRegistry(), state);
        const sinks = new CollectionSinkRegistry();
        const delivered: unknown[][] = [];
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

        let finishModuleLoad!: () => void;
        const modulePromise = new Promise<void>(resolve => {
            finishModuleLoad = () => {
                sinks.register({ kind: "async-chart", handler: change => delivered.push(change.items.map(entry => entry.item)) });
                resolve();
            };
        });

        // TabsEngine starts mounting the pre-paint unwrapped tab page while `/addons/async-chart.js` loads asynchronously.
        assert.equal(
            mountDeferredSurface(real(tabPage), real(page), () => processor.mountDialogSurface(real(tabPage)), () => modulePromise),
            true
        );

        // Hydration runs synchronously before `/addons/async-chart.js` resolves.
        processor.applyChangeSet({
            updates: refill(ChartSinkId, [], [{ key: "p1", item: { x: 1, y: 10 } }, { key: "p2", item: { x: 2, y: 20 } }])
        });

        assert.equal(warnings.length, 0, `unexpected sink warnings while deferred module is in flight: ${JSON.stringify(warnings)}`);
        assert.equal(delivered.length, 0);

        finishModuleLoad();
        await new Promise<void>(resolve => setImmediate(resolve));

        assert.equal(warnings.length, 0, `unexpected warnings after deferred module mount: ${JSON.stringify(warnings)}`);
        assert.deepEqual(delivered, [[], [{ x: 1, y: 10 }, { x: 2, y: 20 }]]);
    });
});

test("synchronous nested refill in the same change set cancels fillHeldCollections microtask so the nested host is not refilled twice", async () => {
    const tagItem = FakeElement.of("ui-badge", { "data-ui-id": String(TagBadgeId), "data-ui-pc": "2" });
    const tagsList = FakeElement.of("ui-items-view", { "data-ui-id": String(TagsListId), "data-ui-pc": "1" }).append(
        makeTemplate({ "data-ui-template": "default" }, tagItem),
        FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "windowed" })
    );
    const outerRow = FakeElement.of("ui-row", { "data-ui-id": String(OuterRowId), "data-ui-pc": "1" }).append(tagsList);
    const outerHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
    outerHost.rect = { left: 0, top: 0, width: 300, height: 160 };

    const outerList = FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", { "data-ui-id": String(OuterListId) }).append(
        makeTemplate({ "data-ui-template": "default" }, outerRow),
        outerHost
    );
    const page = withAttributesList(FakeElement.of("page")).append(outerList);
    fakeDocument.body.replaceChildren(page);

    const metadata = createMetadata();
    const dom = new DomRegistry(real<ParentNode>(page));
    const templates = new ItemsTemplateRegistry(dom);
    const state = new PropertyStateStore();
    const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters: new ConverterRegistry(), rowDecorators: new RowDecoratorRegistry() }, new DomOperationRegistry(), state);
    const virtualization = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
        root: page,
        metadata,
        templates,
        renderer,
        state,
        dom
    }));
    const processor = new UpdateProcessor(
        real(metadata),
        real({ addValueChangeHandler: () => undefined, replayComponents: () => undefined }),
        state,
        renderer,
        templates,
        dom,
        virtualization,
        new CollectionSinkRegistry(),
        real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
    );

    // Seed r0 so HeldCollections.hasRows(TagsListId) is true.
    processor.applyChangeSet({
        updates: [
            ...refill(OuterListId, [], [{ key: "r0", item: { id: "r0" } }]),
            ...refill(TagsListId, ["r0"], [{ key: "t0", item: { id: "t0" } }])
        ]
    });
    await Promise.resolve();

    let refillCount = 0;
    processor.addWindowRefillHandler(() => {
        refillCount++;
    });

    // Insert visible r1 + synchronous Refill(TagsListId, ["r1"]) in one change set: r1's nested host must refill once, not twice.
    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Insert", component: { id: OuterListId, dynamicParameters: [] }, items: [{ key: "r1", index: 1, item: { id: "r1" } }] },
            ...refill(TagsListId, ["r1"], [{ key: "t1", item: { id: "t1" } }])
        ]
    });
    await Promise.resolve();

    assert.equal(refillCount, 1);
});

test("live plain 2-level list holds UIBindingScope.Parent and UIBindingScope.Root template collections and sinks, updates held item values, and purges only on ancestor removal", async () => {
    const SectionsId = 300;
    const SectionRowId = 302;
    const CardsId = 304;
    const CardRowId = 306;
    const RootRolesId = 308;
    const RootRoleItemId = 310;
    const ParentRolesId = 312;
    const ParentRoleItemId = 314;
    const ParentSinkId = 316;

    const rootRoleBinding: WebRenderBindingMetadata = {
        bindingId: 31,
        componentId: RootRoleItemId,
        propertyId: "Title",
        mode: "OneWay",
        itemTemplate: "GlobalRoles[].Title",
        itemTemplateParameters: [
            { kind: "Scope", componentId: SectionRowId, value: null },
            { kind: "Scope", componentId: CardRowId, value: null },
            { kind: "Dynamic", componentId: RootRoleItemId, value: null }
        ]
    };
    const parentRoleBinding: WebRenderBindingMetadata = {
        bindingId: 32,
        componentId: ParentRoleItemId,
        propertyId: "Title",
        mode: "OneWay",
        itemTemplate: "Sections[].Roles[].Title",
        itemTemplateParameters: [
            { kind: "Dynamic", componentId: SectionRowId, value: null },
            { kind: "Scope", componentId: CardRowId, value: null },
            { kind: "Dynamic", componentId: ParentRoleItemId, value: null }
        ]
    };

    const makeCardTemplateBody = (): FakeElement =>
        FakeElement.of("ui-card-row", { "data-ui-id": String(CardRowId), "data-ui-pc": "2" }).append(
            FakeElement.of("ui-select", { "data-ui-id": String(RootRolesId), "data-ui-pc": "2" }).append(
                makeTemplate(
                    { "data-ui-template": "default" },
                    FakeElement.of("ui-option", { "data-ui-id": String(RootRoleItemId), "data-ui-pc": "3", "data-ui-bind-title": "31" })
                ),
                FakeElement.of("ui-select__host", { "data-ui-items-host": "" })
            ),
            FakeElement.of("ui-select", { "data-ui-id": String(ParentRolesId), "data-ui-pc": "2" }).append(
                makeTemplate(
                    { "data-ui-template": "default" },
                    FakeElement.of("ui-option", { "data-ui-id": String(ParentRoleItemId), "data-ui-pc": "3", "data-ui-bind-title": "32" })
                ),
                FakeElement.of("ui-select__host", { "data-ui-items-host": "" })
            ),
            FakeElement.of("ui-chart", { "data-ui-id": String(ParentSinkId), "data-ui-pc": "2", "data-ui-collection-sink": "chart" })
        );

    const makeSectionTemplateBody = (): FakeElement =>
        FakeElement.of("ui-section-row", { "data-ui-id": String(SectionRowId), "data-ui-pc": "1" }).append(
            FakeElement.of("ui-items-view", { "data-ui-id": String(CardsId), "data-ui-pc": "1" }).append(
                makeTemplate({ "data-ui-template": "default" }, makeCardTemplateBody()),
                FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" })
            )
        );

    const sectionsHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" });
    const sectionsList = FakeElement.of("ui-items-view", { "data-ui-id": String(SectionsId) }).append(
        makeTemplate({ "data-ui-template": "default" }, makeSectionTemplateBody()),
        sectionsHost
    );
    const page = withAttributesList(FakeElement.of("page")).append(sectionsList);
    fakeDocument.body.replaceChildren(page);

    const { metadata, operations } = buildTextMetadata([rootRoleBinding, parentRoleBinding]);
    const baseGetTemplateMeta = metadata.getItemsTemplateMetadata;
    metadata.getItemsTemplateMetadata = (componentId: number) =>
        [SectionsId, CardsId, RootRolesId, ParentRolesId].includes(componentId)
            ? { componentId, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item", itemWrapperRole: null }
            : baseGetTemplateMeta(componentId);

    const dom = new DomRegistry(real<ParentNode>(page));
    const templates = new ItemsTemplateRegistry(dom);
    const state = new PropertyStateStore();
    const converters = new ConverterRegistry();
    const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters, rowDecorators: new RowDecoratorRegistry() }, operations, state);
    const patchEngine = new PropertyPatchEngine(new AddressResolver(dom, real(metadata)), operations, { converters }, state);
    const sinks = new CollectionSinkRegistry();
    const sinkDelivered: { readonly target: Element; readonly keys: readonly unknown[]; readonly items: readonly unknown[] }[] = [];

    sinks.register({
        kind: "chart",
        handler: change => sinkDelivered.push({ target: change.component, keys: change.dynamicParameters, items: change.items.map(entry => entry.item) })
    });

    const processor = new UpdateProcessor(
        real(metadata),
        patchEngine,
        state,
        renderer,
        templates,
        dom,
        real({ sync: () => undefined, remove: () => undefined }),
        sinks,
        real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
    );

    // 1. Seed 2 sections with 1 card each, plus RootRoles ([]), ParentRoles (["sec-1"], ["sec-2"]), and ParentSink (["sec-1"]).
    captureWarnings(warnings => {
        processor.applyChangeSet({
            updates: [
                ...refill(SectionsId, [], [
                    { key: "sec-1", item: { id: "sec-1" } },
                    { key: "sec-2", item: { id: "sec-2" } }
                ]),
                ...refill(CardsId, ["sec-1"], [{ key: "c1", item: { id: "c1" } }]),
                ...refill(CardsId, ["sec-2"], [{ key: "c9", item: { id: "c9" } }]),
                ...refill(RootRolesId, [], [
                    { key: "g1", item: { id: "g1", title: "Viewer" } },
                    { key: "g2", item: { id: "g2", title: "Editor" } }
                ]),
                ...refill(ParentRolesId, ["sec-1"], [
                    { key: "p1", item: { id: "p1", title: "Alpha" } }
                ]),
                ...refill(ParentRolesId, ["sec-2"], [
                    { key: "p9", item: { id: "p9", title: "Omega" } }
                ]),
                ...refill(ParentSinkId, ["sec-1"], [
                    { key: "pt1", item: { y: 10 } }
                ])
            ]
        });
        assert.equal(warnings.length, 0, `unexpected warnings on initial plain 2-level refill: ${JSON.stringify(warnings)}`);
    });
    await Promise.resolve();

    const readOptions = (sectionKey: string, cardKey: string, selectId: number): string[] => {
        const card = sectionsHost.querySelector(`[data-ui-key="${sectionKey}"] [data-ui-key="${cardKey}"]`);
        const select = card?.querySelector(`[data-ui-id="${selectId}"]`);

        return [...(select?.querySelectorAll("[data-ui-items-host] > .ui-items-view__item") ?? [])].map(node => node.textContent.trim());
    };

    assert.deepEqual(readOptions("sec-1", "c1", RootRolesId), ["Viewer", "Editor"]);
    assert.deepEqual(readOptions("sec-1", "c1", ParentRolesId), ["Alpha"]);
    assert.deepEqual(readOptions("sec-2", "c9", ParentRolesId), ["Omega"]);

    // 2. Mutate Root option g1 and Parent option p1 via wildcard Value updates on a live plain page (`waitingDialogComponents` is empty, not virtualized).
    processor.applyChangeSet({
        updates: [
            { kind: "Value", address: { component: { id: RootRoleItemId, dynamicParameters: [null, null, "g1"] }, property: "Title" }, value: "Admin" },
            { kind: "Value", address: { component: { id: ParentRoleItemId, dynamicParameters: ["sec-1", null, "p1"] }, property: "Title" }, value: "Alpha Renamed" }
        ]
    });

    // Live already-mounted rows update immediately in place alongside HeldCollections.
    assert.deepEqual(readOptions("sec-1", "c1", RootRolesId), ["Admin", "Editor"]);
    assert.deepEqual(readOptions("sec-2", "c9", RootRolesId), ["Admin", "Editor"]);
    assert.deepEqual(readOptions("sec-1", "c1", ParentRolesId), ["Alpha Renamed"]);
    assert.deepEqual(readOptions("sec-2", "c9", ParentRolesId), ["Omega"]);

    // 3. Insert new card c2 into sec-1 AND append a new parent option p2 + parent sink point pt2 in the SAME change set.
    sinkDelivered.length = 0;
    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Insert", component: { id: CardsId, dynamicParameters: ["sec-1"] }, items: [{ key: "c2", index: 1, item: { id: "c2" } }] },
            { kind: "CollectionChange", action: "Insert", component: { id: ParentRolesId, dynamicParameters: ["sec-1"] }, items: [{ key: "p2", index: 1, item: { id: "p2", title: "Beta" } }] },
            { kind: "CollectionChange", action: "Insert", component: { id: ParentSinkId, dynamicParameters: ["sec-1"] }, items: [{ key: "pt2", index: 1, item: { y: 20 } }] }
        ]
    });
    await Promise.resolve();

    assert.deepEqual(readOptions("sec-1", "c2", RootRolesId), ["Admin", "Editor"]);
    assert.deepEqual(readOptions("sec-1", "c2", ParentRolesId), ["Alpha Renamed", "Beta"]);

    const c2Sink = sectionsHost.querySelector(`[data-ui-key="sec-1"] [data-ui-key="c2"] [data-ui-id="${ParentSinkId}"]`);
    const c2Deliveries = sinkDelivered.filter(entry => entry.target === real(c2Sink));
    assert.deepEqual(c2Deliveries.map(entry => entry.items), [[], [{ y: 10 }], [{ y: 20 }]]);

    // 4. Removing inner card c2 must NOT forget sec-1's ancestor-shared ParentRoles or ParentSink; c3 inserted afterwards still hydrates cleanly.
    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Remove", component: { id: CardsId, dynamicParameters: ["sec-1"] }, items: [{ key: "c2" }] },
            { kind: "CollectionChange", action: "Insert", component: { id: CardsId, dynamicParameters: ["sec-1"] }, items: [{ key: "c3", index: 1, item: { id: "c3" } }] }
        ]
    });
    await Promise.resolve();

    assert.deepEqual(readOptions("sec-1", "c3", ParentRolesId), ["Alpha Renamed", "Beta"]);
    assert.deepEqual(readOptions("sec-1", "c3", RootRolesId), ["Admin", "Editor"]);

    // 4b. Clearing all inner cards (`Reset` with `keys === null` on CardsId) must NOT wipe sec-1's ancestor-shared ParentRoles or ParentSink.
    sinkDelivered.length = 0;
    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Reset", component: { id: CardsId, dynamicParameters: ["sec-1"] }, items: [] }
        ]
    });
    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Insert", component: { id: CardsId, dynamicParameters: ["sec-1"] }, items: [{ key: "c4", index: 0, item: { id: "c4" } }] }
        ]
    });
    await Promise.resolve();

    assert.deepEqual(readOptions("sec-1", "c4", ParentRolesId), ["Alpha Renamed", "Beta"]);
    assert.deepEqual(readOptions("sec-1", "c4", RootRolesId), ["Admin", "Editor"]);
    const c4Sink = sectionsHost.querySelector(`[data-ui-key="sec-1"] [data-ui-key="c4"] [data-ui-id="${ParentSinkId}"]`);
    assert.deepEqual(sinkDelivered.filter(entry => entry.target === real(c4Sink)).map(entry => entry.items), [[], [{ y: 10 }], [{ y: 20 }]]);

    // 5. Removing ancestor section sec-1 purges sec-1's held ParentRoles and ParentSink updates while preserving sec-2 and RootRoles.
    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Remove", component: { id: SectionsId, dynamicParameters: [] }, items: [{ key: "sec-1" }] }
        ]
    });

    const internal = processor as unknown as {
        readonly heldSinkUpdates: ReadonlyMap<number, readonly unknown[]>;
    };
    assert.equal(internal.heldSinkUpdates.has(ParentSinkId), false, "removing ancestor row sec-1 must purge its buffered ParentSink updates");

    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Insert", component: { id: CardsId, dynamicParameters: ["sec-2"] }, items: [{ key: "c10", index: 1, item: { id: "c10" } }] }
        ]
    });
    await Promise.resolve();

    assert.deepEqual(readOptions("sec-2", "c10", ParentRolesId), ["Omega"]);
    assert.deepEqual(readOptions("sec-2", "c10", RootRolesId), ["Admin", "Editor"]);
});

test("deferred surface registers SSR item scopes for UIBindingScope.Root and UIBindingScope.Parent hosts and retains ancestor collections after mount", async () => {
    const SectionsId = 330;
    const SectionRowId = 332;
    const CardsId = 334;
    const CardRowId = 336;
    const RootTagsId = 338;
    const RootTagBadgeId = 340;
    const ParentTagsId = 342;
    const ParentTagBadgeId = 344;
    const ParentSinkId = 346;

    const rootTagBinding: WebRenderBindingMetadata = {
        bindingId: 41,
        componentId: RootTagBadgeId,
        propertyId: "Title",
        mode: "OneWay",
        itemTemplate: "GlobalTags[].Text",
        itemTemplateParameters: [
            { kind: "Scope", componentId: SectionRowId, value: null },
            { kind: "Scope", componentId: CardRowId, value: null },
            { kind: "Dynamic", componentId: RootTagBadgeId, value: null }
        ]
    };
    const parentTagBinding: WebRenderBindingMetadata = {
        bindingId: 42,
        componentId: ParentTagBadgeId,
        propertyId: "Title",
        mode: "OneWay",
        itemTemplate: "Sections[].Tags[].Text",
        itemTemplateParameters: [
            { kind: "Dynamic", componentId: SectionRowId, value: null },
            { kind: "Scope", componentId: CardRowId, value: null },
            { kind: "Dynamic", componentId: ParentTagBadgeId, value: null }
        ]
    };

    const makeRenderedTag = (badgeId: number, bindingId: string, key: string, text: string): FakeElement =>
        FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(
            withText(FakeElement.of("ui-badge", { "data-ui-id": String(badgeId), "data-ui-pc": "3", "data-ui-bind-title": bindingId }, "div"), text)
        );

    const makeCardBody = (rootTags: FakeElement[] = [], parentTags: FakeElement[] = []): FakeElement =>
        FakeElement.of("ui-card-row", { "data-ui-id": String(CardRowId), "data-ui-pc": "2" }).append(
            FakeElement.of("ui-items-view", { "data-ui-id": String(RootTagsId), "data-ui-pc": "2" }).append(
                makeTemplate(
                    { "data-ui-template": "default" },
                    FakeElement.of("ui-badge", { "data-ui-id": String(RootTagBadgeId), "data-ui-pc": "3", "data-ui-bind-title": "41" })
                ),
                FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(...rootTags)
            ),
            FakeElement.of("ui-items-view", { "data-ui-id": String(ParentTagsId), "data-ui-pc": "2" }).append(
                makeTemplate(
                    { "data-ui-template": "default" },
                    FakeElement.of("ui-badge", { "data-ui-id": String(ParentTagBadgeId), "data-ui-pc": "3", "data-ui-bind-title": "42" })
                ),
                FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(...parentTags)
            ),
            FakeElement.of("ui-chart", { "data-ui-id": String(ParentSinkId), "data-ui-pc": "2", "data-ui-collection-sink": "chart" })
        );

    const ssrCard1RootTag = makeRenderedTag(RootTagBadgeId, "41", "rt-1", "global-1");
    const ssrCard1ParentTag = makeRenderedTag(ParentTagBadgeId, "42", "pt-1", "sec-tag-1");
    const ssrCard2RootTag = makeRenderedTag(RootTagBadgeId, "41", "rt-1", "global-1");
    const ssrCard2ParentTag = makeRenderedTag(ParentTagBadgeId, "42", "pt-1", "sec-tag-1");

    const ssrCard1 = FakeElement.of("ui-items-view__item", { "data-ui-key": "c1" }).append(makeCardBody([ssrCard1RootTag], [ssrCard1ParentTag]));
    const ssrCard2 = FakeElement.of("ui-items-view__item", { "data-ui-key": "c2" }).append(makeCardBody([ssrCard2RootTag], [ssrCard2ParentTag]));

    const makeSectionBody = (cards: FakeElement[] = []): FakeElement =>
        FakeElement.of("ui-section-row", { "data-ui-id": String(SectionRowId), "data-ui-pc": "1" }).append(
            FakeElement.of("ui-items-view", { "data-ui-id": String(CardsId), "data-ui-pc": "1" }).append(
                makeTemplate({ "data-ui-template": "default" }, makeCardBody()),
                FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(...cards)
            )
        );

    const ssrSection1 = FakeElement.of("ui-items-view__item", { "data-ui-key": "sec-1" }).append(makeSectionBody([ssrCard1, ssrCard2]));
    const sectionsHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(ssrSection1);
    const sectionsList = FakeElement.of("ui-items-view", { "data-ui-id": String(SectionsId) }).append(
        makeTemplate({ "data-ui-template": "default" }, makeSectionBody()),
        sectionsHost
    );

    const drawerTemplate = makeTemplate({ "data-ui-drawer-template": "" }, sectionsList);
    const drawerSurface = withAttributesList(FakeElement.of("ui-drawer__surface")).append(drawerTemplate);
    const page = withAttributesList(FakeElement.of("page")).append(drawerSurface);
    fakeDocument.body.replaceChildren(page);

    const { metadata, operations } = buildTextMetadata([rootTagBinding, parentTagBinding]);
    metadata.getItemsTemplateMetadata = (componentId: number) =>
        [SectionsId, CardsId, RootTagsId, ParentTagsId].includes(componentId)
            ? { componentId, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item", itemWrapperRole: null }
            : undefined;

    const dom = new DomRegistry(real<ParentNode>(page));
    const templates = new ItemsTemplateRegistry(dom);
    const state = new PropertyStateStore();
    const converters = new ConverterRegistry();
    const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters, rowDecorators: new RowDecoratorRegistry() }, operations, state);
    const patchEngine = new PropertyPatchEngine(new AddressResolver(dom, real(metadata)), operations, { converters }, state);
    const sinks = new CollectionSinkRegistry();
    const sinkDelivered: { readonly target: Element; readonly items: readonly unknown[] }[] = [];

    sinks.register({
        kind: "chart",
        handler: change => sinkDelivered.push({ target: change.component, items: change.items.map(entry => entry.item) })
    });

    const processor = new UpdateProcessor(
        real(metadata),
        patchEngine,
        state,
        renderer,
        templates,
        dom,
        real({ sync: () => undefined, remove: () => undefined }),
        sinks,
        real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
    );

    const hydration: ServerChangeSet = {
        updates: [
            ...refill(SectionsId, [], [{ key: "sec-1", item: { id: "sec-1" } }]),
            ...refill(CardsId, ["sec-1"], [
                { key: "c1", item: { id: "c1" } },
                { key: "c2", item: { id: "c2" } }
            ]),
            ...refill(RootTagsId, [], [{ key: "rt-1", item: { id: "rt-1", text: "global-1" } }]),
            ...refill(ParentTagsId, ["sec-1"], [{ key: "pt-1", item: { id: "pt-1", text: "sec-tag-1" } }]),
            ...refill(ParentSinkId, ["sec-1"], [{ key: "sp-1", item: { v: 42 } }])
        ]
    };

    processor.registerServerRenderedItems(hydration);
    processor.applyChangeSet(hydration);

    // Mount deferred drawer with unchanged items: SSR Root and Parent tag nodes in both c1 and c2 must stay preserved in place!
    (drawerTemplate as FakeElement & { replaceWith(fragment: FakeElement): void }).replaceWith(
        (drawerTemplate as FakeElement & { content: FakeElement }).content
    );
    processor.mountDialogSurface(real(drawerSurface));

    assert.equal(sectionsHost.querySelector(`[data-ui-key="c1"] [data-ui-id="${RootTagsId}"] [data-ui-key="rt-1"]`), ssrCard1RootTag);
    assert.equal(sectionsHost.querySelector(`[data-ui-key="c1"] [data-ui-id="${ParentTagsId}"] [data-ui-key="pt-1"]`), ssrCard1ParentTag);
    assert.equal(sectionsHost.querySelector(`[data-ui-key="c2"] [data-ui-id="${RootTagsId}"] [data-ui-key="rt-1"]`), ssrCard2RootTag);
    assert.equal(sectionsHost.querySelector(`[data-ui-key="c2"] [data-ui-id="${ParentTagsId}"] [data-ui-key="pt-1"]`), ssrCard2ParentTag);

    // Adding a 3rd card c3 AFTER mountDialogSurface (`pruneRows` + sink replay) must still hydrate RootTags, ParentTags, and ParentSink!
    sinkDelivered.length = 0;
    processor.applyChangeSet({
        updates: [
            { kind: "Value", address: { component: { id: ParentTagBadgeId, dynamicParameters: ["sec-1", null, "pt-1"] }, property: "Title" }, value: "sec-tag-1-v2" },
            { kind: "CollectionChange", action: "Insert", component: { id: CardsId, dynamicParameters: ["sec-1"] }, items: [{ key: "c3", index: 2, item: { id: "c3" } }] }
        ]
    });
    await Promise.resolve();

    const c1ParentTexts = [...(sectionsHost.querySelectorAll(`[data-ui-key="c1"] [data-ui-id="${ParentTagsId}"] [data-ui-items-host] > .ui-items-view__item`) ?? [])].map(node => node.textContent.trim());
    assert.deepEqual(c1ParentTexts, ["sec-tag-1-v2"]);

    const c3RootTexts = [...(sectionsHost.querySelectorAll(`[data-ui-key="c3"] [data-ui-id="${RootTagsId}"] [data-ui-items-host] > .ui-items-view__item`) ?? [])].map(node => node.textContent.trim());
    const c3ParentTexts = [...(sectionsHost.querySelectorAll(`[data-ui-key="c3"] [data-ui-id="${ParentTagsId}"] [data-ui-items-host] > .ui-items-view__item`) ?? [])].map(node => node.textContent.trim());
    assert.deepEqual(c3RootTexts, ["global-1"]);
    assert.deepEqual(c3ParentTexts, ["sec-tag-1-v2"]);

    const c3Sink = sectionsHost.querySelector(`[data-ui-key="c3"] [data-ui-id="${ParentSinkId}"]`);
    assert.deepEqual(sinkDelivered.filter(entry => entry.target === real(c3Sink)).map(entry => entry.items), [[], [{ v: 42 }]]);
});

test("virtualized inner list inside outer section hydrates UIBindingScope.Parent, UIBindingScope.Root, and off-screen row sinks after item Value updates", async () => {
    const SectionsId = 360;
    const SectionRowId = 362;
    const VirtualCardsId = 364;
    const CardRowId = 366;
    const RootRolesId = 368;
    const RootRoleItemId = 370;
    const ParentRolesId = 372;
    const ParentRoleItemId = 374;
    const RowSinkId = 376;

    const rootRoleBinding: WebRenderBindingMetadata = {
        bindingId: 51,
        componentId: RootRoleItemId,
        propertyId: "Title",
        mode: "OneWay",
        itemTemplate: "GlobalRoles[].Title",
        itemTemplateParameters: [
            { kind: "Scope", componentId: SectionRowId, value: null },
            { kind: "Scope", componentId: CardRowId, value: null },
            { kind: "Dynamic", componentId: RootRoleItemId, value: null }
        ]
    };
    const parentRoleBinding: WebRenderBindingMetadata = {
        bindingId: 52,
        componentId: ParentRoleItemId,
        propertyId: "Title",
        mode: "OneWay",
        itemTemplate: "Sections[].Roles[].Title",
        itemTemplateParameters: [
            { kind: "Dynamic", componentId: SectionRowId, value: null },
            { kind: "Scope", componentId: CardRowId, value: null },
            { kind: "Dynamic", componentId: ParentRoleItemId, value: null }
        ]
    };

    const cardBody = FakeElement.of("ui-card-row", { "data-ui-id": String(CardRowId), "data-ui-pc": "2" }).append(
        FakeElement.of("ui-select", { "data-ui-id": String(RootRolesId), "data-ui-pc": "2" }).append(
            makeTemplate(
                { "data-ui-template": "default" },
                FakeElement.of("ui-option", { "data-ui-id": String(RootRoleItemId), "data-ui-pc": "3", "data-ui-bind-title": "51" })
            ),
            FakeElement.of("ui-select__host", { "data-ui-items-host": "" })
        ),
        FakeElement.of("ui-select", { "data-ui-id": String(ParentRolesId), "data-ui-pc": "2" }).append(
            makeTemplate(
                { "data-ui-template": "default" },
                FakeElement.of("ui-option", { "data-ui-id": String(ParentRoleItemId), "data-ui-pc": "3", "data-ui-bind-title": "52" })
            ),
            FakeElement.of("ui-select__host", { "data-ui-items-host": "" })
        ),
        FakeElement.of("ui-chart", { "data-ui-id": String(RowSinkId), "data-ui-pc": "2", "data-ui-collection-sink": "chart" })
    );

    const sectionsHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" });
    const sectionsList = FakeElement.of("ui-items-view", { "data-ui-id": String(SectionsId) }).append(
        makeTemplate(
            { "data-ui-template": "default" },
            FakeElement.of("ui-section-row", { "data-ui-id": String(SectionRowId), "data-ui-pc": "1" }).append(
                FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", { "data-ui-id": String(VirtualCardsId), "data-ui-pc": "1" }).append(
                    makeTemplate({ "data-ui-template": "default" }, cardBody),
                    FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" })
                )
            )
        ),
        sectionsHost
    );
    const page = withAttributesList(FakeElement.of("page")).append(sectionsList);
    fakeDocument.body.replaceChildren(page);

    const { metadata, operations } = buildTextMetadata([rootRoleBinding, parentRoleBinding]);
    metadata.getItemsTemplateMetadata = (componentId: number) =>
        [SectionsId, VirtualCardsId, RootRolesId, ParentRolesId].includes(componentId)
            ? { componentId, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item", itemWrapperRole: null }
            : undefined;

    const dom = new DomRegistry(real<ParentNode>(page));
    const templates = new ItemsTemplateRegistry(dom);
    const state = new PropertyStateStore();
    const converters = new ConverterRegistry();
    const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters, rowDecorators: new RowDecoratorRegistry() }, operations, state);
    const patchEngine = new PropertyPatchEngine(new AddressResolver(dom, real(metadata)), operations, { converters }, state);
    const virtualization = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
        root: page,
        metadata,
        templates,
        renderer,
        state,
        dom
    }));
    const sinks = new CollectionSinkRegistry();
    const sinkDelivered: { readonly target: Element; readonly items: readonly unknown[] }[] = [];

    sinks.register({
        kind: "chart",
        handler: change => sinkDelivered.push({ target: change.component, items: change.items.map(entry => entry.item) })
    });

    const processor = new UpdateProcessor(
        real(metadata),
        patchEngine,
        state,
        renderer,
        templates,
        dom,
        virtualization,
        sinks,
        real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
    );

    processor.applyChangeSet({
        updates: refill(SectionsId, [], [{ key: "sec-1", item: { id: "sec-1" } }])
    });
    const virtualHost = sectionsHost.querySelector(`[data-ui-host-mode="virtualized"]`)!;
    virtualHost.rect = { left: 0, top: 0, width: 320, height: 160 };

    const cards = Array.from({ length: 40 }, (_, index) => ({ key: `vc-${index}`, item: { id: `vc-${index}` } }));
    captureWarnings(warnings => {
        processor.applyChangeSet({
            updates: [
                ...refill(VirtualCardsId, ["sec-1"], cards),
                ...refill(RootRolesId, [], [{ key: "gr-1", item: { id: "gr-1", title: "Reader" } }]),
                ...refill(ParentRolesId, ["sec-1"], [{ key: "pr-1", item: { id: "pr-1", title: "Reviewer" } }]),
                ...refill(RowSinkId, ["sec-1", "vc-36"], [{ key: "pt-36", item: { score: 98 } }])
            ]
        });
        assert.equal(warnings.length, 0, `unexpected warnings on off-screen virtualized row sink/collection refill: ${JSON.stringify(warnings)}`);
    });
    await Promise.resolve();

    assert.equal(virtualHost.children.some(el => el.getAttribute("data-ui-key") === "vc-36"), false, "vc-36 starts off-screen");

    // Mutate both Root and Parent option titles while vc-36 is off-screen and vc-0 is on-screen.
    processor.applyChangeSet({
        updates: [
            { kind: "Value", address: { component: { id: RootRoleItemId, dynamicParameters: [null, null, "gr-1"] }, property: "Title" }, value: "Maintainer" },
            { kind: "Value", address: { component: { id: ParentRoleItemId, dynamicParameters: ["sec-1", null, "pr-1"] }, property: "Title" }, value: "Approver" }
        ]
    });

    const vc0 = virtualHost.children.find(el => el.getAttribute("data-ui-key") === "vc-0");
    assert.deepEqual([...(vc0?.querySelectorAll(`[data-ui-id="${RootRolesId}"] [data-ui-items-host] > .ui-items-view__item`) ?? [])].map(node => node.textContent.trim()), ["Maintainer"]);
    assert.deepEqual([...(vc0?.querySelectorAll(`[data-ui-id="${ParentRolesId}"] [data-ui-items-host] > .ui-items-view__item`) ?? [])].map(node => node.textContent.trim()), ["Approver"]);

    // Scroll virtualHost down to bring vc-36 into view (default estimated item height is 32px -> 36 * 32 = 1152 within [1120, 1240]).
    virtualHost.scrollTop = 1120;
    virtualization.sync(real(virtualHost));
    await Promise.resolve();

    const vc36 = virtualHost.children.find(el => el.getAttribute("data-ui-key") === "vc-36");
    assert.notEqual(vc36, undefined, "vc-36 must mount after scrolling");

    const vc36Root = [...(vc36?.querySelectorAll(`[data-ui-id="${RootRolesId}"] [data-ui-items-host] > .ui-items-view__item`) ?? [])].map(node => node.textContent.trim());
    const vc36Parent = [...(vc36?.querySelectorAll(`[data-ui-id="${ParentRolesId}"] [data-ui-items-host] > .ui-items-view__item`) ?? [])].map(node => node.textContent.trim());
    assert.deepEqual(vc36Root, ["Maintainer"]);
    assert.deepEqual(vc36Parent, ["Approver"]);

    const vc36Sink = vc36?.querySelector(`[data-ui-id="${RowSinkId}"]`);
    assert.deepEqual(sinkDelivered.filter(entry => entry.target === real(vc36Sink)).map(entry => entry.items), [[], [{ score: 98 }]]);
});

test("3-level Outer -> Middle (UIBindingScope.Root) -> Inner (UIBindingScope.Relative) wildcard collections hydrate SSR deferred rows, update live and future outer rows, and survive outer Reset", async () => {
    const SectionsId = 400;
    const SectionRowId = 402;
    const CategoriesId = 404;
    const CategoryRowId = 406;
    const SubItemsId = 408;
    const SubItemBadgeId = 410;

    const subItemBinding: WebRenderBindingMetadata = {
        bindingId: 61,
        componentId: SubItemBadgeId,
        propertyId: "Title",
        mode: "OneWay",
        itemTemplate: "Categories[].SubItems[].Name",
        itemTemplateParameters: [
            { kind: "Scope", componentId: SectionRowId, value: null },
            { kind: "Dynamic", componentId: CategoryRowId, value: null },
            { kind: "Dynamic", componentId: SubItemBadgeId, value: null }
        ]
    };

    const makeRenderedSubItem = (key: string, text: string): FakeElement =>
        FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(
            withText(FakeElement.of("ui-badge", { "data-ui-id": String(SubItemBadgeId), "data-ui-pc": "3", "data-ui-bind-title": "61" }, "div"), text)
        );

    const makeCategoryBody = (subItems: FakeElement[] = []): FakeElement =>
        FakeElement.of("ui-cat-row", { "data-ui-id": String(CategoryRowId), "data-ui-pc": "2" }).append(
            FakeElement.of("ui-items-view", { "data-ui-id": String(SubItemsId), "data-ui-pc": "2" }).append(
                makeTemplate(
                    { "data-ui-template": "default" },
                    FakeElement.of("ui-badge", { "data-ui-id": String(SubItemBadgeId), "data-ui-pc": "3", "data-ui-bind-title": "61" })
                ),
                FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(...subItems)
            )
        );

    const makeSectionBody = (categories: FakeElement[] = []): FakeElement =>
        FakeElement.of("ui-section-row", { "data-ui-id": String(SectionRowId), "data-ui-pc": "1" }).append(
            FakeElement.of("ui-items-view", { "data-ui-id": String(CategoriesId), "data-ui-pc": "1" }).append(
                makeTemplate({ "data-ui-template": "default" }, makeCategoryBody()),
                FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(...categories)
            )
        );

    const ssrSub1 = makeRenderedSubItem("sub-1", "Sword");
    const ssrCat1 = FakeElement.of("ui-items-view__item", { "data-ui-key": "cat-1" }).append(makeCategoryBody([ssrSub1]));
    const ssrSec1 = FakeElement.of("ui-items-view__item", { "data-ui-key": "sec-1" }).append(makeSectionBody([ssrCat1]));
    const sectionsHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(ssrSec1);
    const sectionsList = FakeElement.of("ui-items-view", { "data-ui-id": String(SectionsId) }).append(
        makeTemplate({ "data-ui-template": "default" }, makeSectionBody()),
        sectionsHost
    );

    const drawerTemplate = makeTemplate({ "data-ui-drawer-template": "" }, sectionsList);
    const drawerSurface = withAttributesList(FakeElement.of("ui-drawer__surface")).append(drawerTemplate);
    const page = withAttributesList(FakeElement.of("page")).append(drawerSurface);
    fakeDocument.body.replaceChildren(page);

    const { metadata, operations } = buildTextMetadata([subItemBinding]);
    metadata.getItemsTemplateMetadata = (componentId: number) =>
        [SectionsId, CategoriesId, SubItemsId].includes(componentId)
            ? { componentId, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item", itemWrapperRole: null }
            : undefined;

    const dom = new DomRegistry(real<ParentNode>(page));
    const templates = new ItemsTemplateRegistry(dom);
    const state = new PropertyStateStore();
    const converters = new ConverterRegistry();
    const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters, rowDecorators: new RowDecoratorRegistry() }, operations, state);
    const patchEngine = new PropertyPatchEngine(new AddressResolver(dom, real(metadata)), operations, { converters }, state);
    const processor = new UpdateProcessor(
        real(metadata),
        patchEngine,
        state,
        renderer,
        templates,
        dom,
        real({ sync: () => undefined, remove: () => undefined }),
        new CollectionSinkRegistry(),
        real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
    );

    const hydration: ServerChangeSet = {
        updates: [
            ...refill(SectionsId, [], [{ key: "sec-1", item: { id: "sec-1" } }]),
            ...refill(CategoriesId, [], [{ key: "cat-1", item: { id: "cat-1" } }]),
            ...refill(SubItemsId, [null, "cat-1"], [{ key: "sub-1", item: { id: "sub-1", name: "Sword" } }])
        ]
    };

    processor.registerServerRenderedItems(hydration);
    processor.applyChangeSet(hydration);

    (drawerTemplate as FakeElement & { replaceWith(fragment: FakeElement): void }).replaceWith(
        (drawerTemplate as FakeElement & { content: FakeElement }).content
    );
    processor.mountDialogSurface(real(drawerSurface));

    // Unchanged 3rd-level SSR node inside `[null, "cat-1"]` stays preserved without re-cloning.
    assert.equal(sectionsHost.querySelector(`[data-ui-key="sec-1"] [data-ui-key="cat-1"] [data-ui-key="sub-1"]`), ssrSub1);

    const readSubItems = (secKey: string): string[] =>
        [...(sectionsHost.querySelectorAll(`[data-ui-key="${secKey}"] [data-ui-key="cat-1"] [data-ui-id="${SubItemsId}"] [data-ui-items-host] > .ui-items-view__item`) ?? [])]
            .map(node => node.textContent.trim());

    // Live incremental Insert + item Value push on `[null, "cat-1"]` updates live sec-1 AND HeldCollections.
    processor.applyChangeSet({
        updates: [
            { kind: "Value", address: { component: { id: SubItemBadgeId, dynamicParameters: [null, "cat-1", "sub-1"] }, property: "Title" }, value: "Greatsword" },
            { kind: "CollectionChange", action: "Insert", component: { id: SubItemsId, dynamicParameters: [null, "cat-1"] }, items: [{ key: "sub-2", index: 1, item: { id: "sub-2", name: "Shield" } }] },
            { kind: "CollectionChange", action: "Insert", component: { id: SectionsId, dynamicParameters: [] }, items: [{ key: "sec-2", index: 1, item: { id: "sec-2" } }] }
        ]
    });
    await Promise.resolve();
    await Promise.resolve();

    assert.deepEqual(readSubItems("sec-1"), ["Greatsword", "Shield"]);
    assert.deepEqual(readSubItems("sec-2"), ["Greatsword", "Shield"]);

    // Resetting outer Sections (`Sections.Clear()`) must NOT drop `[null, "cat-1"]` because its index-0 slot is wildcard `null`.
    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Reset", component: { id: SectionsId, dynamicParameters: [] }, items: [] }
        ]
    });
    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Insert", component: { id: SectionsId, dynamicParameters: [] }, items: [{ key: "sec-3", index: 0, item: { id: "sec-3" } }] }
        ]
    });
    await Promise.resolve();
    await Promise.resolve();

    assert.deepEqual(readSubItems("sec-3"), ["Greatsword", "Shield"]);
});

test("PropertyPatchEngine preserves Root, Parent, and wildcard-scoped PropertyStateStore entries across inner row removal and restores confirmed baselines", async () => {
    const SectionsId = 430;
    const SectionRowId = 432;
    const CardsId = 434;
    const CardRowId = 436;
    const RootBadgeId = 438;
    const ParentBadgeId = 440;

    const rootBadgeBinding: WebRenderBindingMetadata = {
        bindingId: 71,
        componentId: RootBadgeId,
        propertyId: "Title",
        mode: "TwoWay"
    };
    const parentBadgeBinding: WebRenderBindingMetadata = {
        bindingId: 72,
        componentId: ParentBadgeId,
        propertyId: "Title",
        mode: "TwoWay",
        itemTemplate: "Sections[].Status",
        itemTemplateParameters: [{ kind: "Dynamic", componentId: SectionRowId, value: null }]
    };

    const makeCardBody = (): FakeElement =>
        FakeElement.of("ui-card-row", { "data-ui-id": String(CardRowId), "data-ui-pc": "2" }).append(
            FakeElement.of("ui-badge", { "data-ui-id": String(RootBadgeId), "data-ui-pc": "2", "data-ui-bind-title": "71", "data-ui-value-binding": "71" }),
            FakeElement.of("ui-badge", { "data-ui-id": String(ParentBadgeId), "data-ui-pc": "2", "data-ui-bind-title": "72", "data-ui-value-binding": "72" })
        );

    const sectionsHost = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" });
    const sectionsList = FakeElement.of("ui-items-view", { "data-ui-id": String(SectionsId) }).append(
        makeTemplate(
            { "data-ui-template": "default" },
            FakeElement.of("ui-section-row", { "data-ui-id": String(SectionRowId), "data-ui-pc": "1" }).append(
                FakeElement.of("ui-items-view", { "data-ui-id": String(CardsId), "data-ui-pc": "1" }).append(
                    makeTemplate({ "data-ui-template": "default" }, makeCardBody()),
                    FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" })
                )
            )
        ),
        sectionsHost
    );
    const page = withAttributesList(FakeElement.of("page")).append(sectionsList);
    fakeDocument.body.replaceChildren(page);

    const { metadata, operations } = buildTextMetadata([rootBadgeBinding, parentBadgeBinding]);
    metadata.getItemsTemplateMetadata = (componentId: number) =>
        [SectionsId, CardsId].includes(componentId)
            ? { componentId, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item", itemWrapperRole: null }
            : undefined;

    const dom = new DomRegistry(real<ParentNode>(page));
    const templates = new ItemsTemplateRegistry(dom);
    const state = new PropertyStateStore();
    const converters = new ConverterRegistry();
    const renderer = new ItemsTemplateRenderer(real(metadata), templates, { converters, rowDecorators: new RowDecoratorRegistry() }, operations, state);
    const patchEngine = new PropertyPatchEngine(new AddressResolver(dom, real(metadata)), operations, { converters }, state);
    const processor = new UpdateProcessor(
        real(metadata),
        patchEngine,
        state,
        renderer,
        templates,
        dom,
        real({ sync: () => undefined, remove: () => undefined }),
        new CollectionSinkRegistry(),
        real({ holds: () => false, standsInRowsOf: () => false, heldChanged: () => undefined })
    );

    processor.applyChangeSet({
        updates: [
            ...refill(SectionsId, [], [{ key: "sec-1", item: { id: "sec-1", status: "Initial" } }]),
            ...refill(CardsId, ["sec-1"], [
                { key: "c1", item: { id: "c1" } },
                { key: "c2", item: { id: "c2" } }
            ]),
            { kind: "Value", address: { component: { id: RootBadgeId, dynamicParameters: [] }, property: "Title" }, value: "Global Online" },
            { kind: "Value", address: { component: { id: ParentBadgeId, dynamicParameters: ["sec-1"] }, property: "Title" }, value: "Section Active" }
        ]
    });

    // Removing the first inner row c1 (`resolvedAddresses[0]`) must NOT delete `[]` or `["sec-1"]` from PropertyStateStore!
    processor.applyChangeSet({
        updates: [
            { kind: "CollectionChange", action: "Remove", component: { id: CardsId, dynamicParameters: ["sec-1"] }, items: [{ key: "c1" }] },
            { kind: "CollectionChange", action: "Insert", component: { id: CardsId, dynamicParameters: ["sec-1"] }, items: [{ key: "c3", index: 1, item: { id: "c3" } }] }
        ]
    });

    const c3RootBadge = sectionsHost.querySelector(`[data-ui-key="c3"] [data-ui-id="${RootBadgeId}"]`)!;
    assert.equal(c3RootBadge.textContent.trim(), "Global Online");
    assert.equal(state.get({ componentId: ParentBadgeId, propertyId: "Title" }, ["sec-1"]), "Section Active");

    // Draft edit + restoreBoundValue on c2 finds the server-confirmed baselines pushed under `[]` and `["sec-1"]`.
    const c2RootBadge = sectionsHost.querySelector(`[data-ui-key="c2"] [data-ui-id="${RootBadgeId}"]`)!;
    const c2ParentBadge = sectionsHost.querySelector(`[data-ui-key="c2"] [data-ui-id="${ParentBadgeId}"]`)!;
    c2RootBadge.textContent = "Draft Root";
    c2ParentBadge.textContent = "Draft Parent";
    patchEngine.restoreBoundValue(real(c2RootBadge), ["sec-1", "c2"]);
    patchEngine.restoreBoundValue(real(c2ParentBadge), ["sec-1", "c2"]);
    assert.equal(c2RootBadge.textContent.trim(), "Global Online");
    assert.equal(c2ParentBadge.textContent.trim(), "Section Active");
});
