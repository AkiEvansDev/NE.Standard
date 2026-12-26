// Regression tests for `CompiledTemplatePlan` channel scoping (`NonStructuralCustomOperations`, static `.ui-card__header--empty`,
// `Property` `value`/`checked` guard) and `ItemsTemplateRenderer` plan-cache invalidation on converter, operation, and static-word updates.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, fakeDocument, installFakeDom, real } from "./fake-dom.ts";
import type { WebRenderBindingMetadata, WebRenderPropertyDefinitionMetadata, WebUIMetadata } from "../src/metadata/metadata-index.ts";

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
    NodeFilter: { SHOW_ELEMENT: 1 }
});

const baseCreateElement = fakeDocument.createElement.bind(fakeDocument);
Object.assign(fakeDocument, {
    createTreeWalker,
    createElement: (tagName: string): FakeElement => withAttributesList(baseCreateElement(tagName))
});

const {
    BindingAttributePrefix, CardHeaderClass, CardHeaderEmptyClass, ComponentIdAttribute, TemplateAttribute
} = await import("../src/addressing/dom-attributes.ts");
const { AddressResolver } = await import("../src/addressing/address-resolver.ts");
const { DomRegistry } = await import("../src/addressing/dom-registry.ts");
const { ConverterRegistry } = await import("../src/extensions/converters.ts");
const { compileTemplatePlan } = await import("../src/items/items-template-plan.ts");
const { ItemsTemplateRegistry } = await import("../src/items/items-template-registry.ts");
const { ItemsTemplateRenderer } = await import("../src/items/items-template-renderer.ts");
const { RowDecoratorRegistry } = await import("../src/items/row-decorators.ts");
const { MetadataIndex } = await import("../src/metadata/metadata-index.ts");
const { clientStrings } = await import("../src/rendering/client-strings.ts");
const { rewritePageWords } = await import("../src/runtime/page-words.ts");
const { PropertyStateStore } = await import("../src/state/property-state-store.ts");
const { DomOperationRegistry } = await import("../src/updates/dom-operation-registry.ts");
const { PropertyPatchEngine } = await import("../src/updates/property-patch-engine.ts");

function attachTemplateContent(template: FakeElement, content: FakeElement): HTMLTemplateElement {
    const wrappedContent = withAttributesList(content);
    const cloneContent = FakeElement.prototype.cloneNode;

    const duplicateSubtree = (source: FakeElement): FakeElement => {
        const copy = withAttributesList(cloneContent.call(source, false));

        for (const child of source.children)
            copy.append(duplicateSubtree(child));

        return copy;
    };

    wrappedContent.cloneNode = function (this: FakeElement, deep?: boolean): FakeElement {
        return deep ? duplicateSubtree(this) : withAttributesList(cloneContent.call(this, false));
    };

    Object.defineProperty(template, "content", { value: wrappedContent, configurable: true });

    return real<HTMLTemplateElement>(template);
}

function buildMetadata(
    propertyDefinitions: readonly Omit<WebRenderPropertyDefinitionMetadata, "componentTypeKey">[],
    bindings: readonly WebRenderBindingMetadata[],
    words: WebUIMetadata["words"] = []
) {
    const payload: WebUIMetadata = {
        propertyDefinitions: propertyDefinitions.map(definition => ({ componentTypeKey: "standard.test", ...definition })),
        bindings,
        events: [],
        items: [{ componentId: 10 }],
        itemsFilterSort: [],
        interactions: [],
        validations: [],
        words
    };

    return new MetadataIndex(payload);
}

function itemBinding(bindingId: number, componentId: number, propertyId: string, path: string): WebRenderBindingMetadata {
    return {
        bindingId,
        componentId,
        propertyId,
        mode: "OneWay",
        itemTemplate: path,
        itemTemplateParameters: []
    };
}

test("NonStructuralCustomOperations claim narrow channels without disabling skipsInitialNull on sibling properties", () => {
    const converters = new ConverterRegistry();
    const rowRoot = withAttributesList(FakeElement.of("ui-button", { [ComponentIdAttribute]: "12" }));
    const titleSpan = withAttributesList(FakeElement.of("ui-text__title"));
    const descriptionSpan = withAttributesList(FakeElement.of("ui-text__description"));
    const companionInput = withAttributesList(FakeElement.of("ui-input", {}, "input"));

    rowRoot.setAttribute(`${BindingAttributePrefix}enabled`, "1");
    rowRoot.setAttribute(`${BindingAttributePrefix}height`, "2");
    rowRoot.setAttribute(`${BindingAttributePrefix}title`, "3");
    rowRoot.setAttribute(`${BindingAttributePrefix}form-id`, "4");
    rowRoot.setAttribute(`${BindingAttributePrefix}description`, "5");
    companionInput.setAttribute(`${BindingAttributePrefix}custom-form`, "6");
    rowRoot.setAttribute(`${BindingAttributePrefix}aria-label`, "7");
    rowRoot.append(titleSpan, descriptionSpan, companionInput);

    const metadata = buildMetadata(
        [
            {
                propertyId: "p1",
                propertyName: "Enabled",
                operations: [
                    { kind: "ToggleClass", name: "ui-disabled", target: "root", condition: "IsFalse" },
                    { kind: "row-idle", target: "root" }
                ]
            },
            {
                propertyId: "p2",
                propertyName: "Height",
                operations: [
                    { kind: "Style", name: "--ui-height", target: "root" },
                    { kind: "content-fills", target: "root" }
                ]
            },
            {
                propertyId: "p3",
                propertyName: "Title",
                operations: [
                    { kind: "Text", target: ".ui-text__title" },
                    { kind: "tooltip-name", name: "aria-label", target: "root" }
                ]
            },
            {
                propertyId: "p4",
                propertyName: "FormId",
                operations: [{ kind: "form-owner" }]
            },
            {
                propertyId: "p5",
                propertyName: "Description",
                operations: [{ kind: "Text", target: ".ui-text__description" }]
            },
            {
                propertyId: "p6",
                propertyName: "CustomForm",
                operations: [{ kind: "Attribute", name: "form" }]
            },
            {
                propertyId: "p7",
                propertyName: "AriaLabel",
                operations: [{ kind: "Attribute", name: "aria-label", target: "root" }]
            }
        ],
        [
            itemBinding(1, 12, "p1", "Enabled"),
            itemBinding(2, 12, "p2", "Height"),
            itemBinding(3, 12, "p3", "Title"),
            itemBinding(4, 12, "p4", "FormId"),
            itemBinding(5, 12, "p5", "Description"),
            itemBinding(6, 12, "p6", "CustomForm"),
            itemBinding(7, 12, "p7", "AriaLabel")
        ]
    );

    const plan = compileTemplatePlan(
        real(rowRoot),
        metadata,
        converters,
        id => `[${ComponentIdAttribute}="${id}"]`
    );

    const byBindingId = new Map(plan.entries.map(entry => [entry.bindingId, entry]));

    // Description targets `.ui-text__description`, untouched by row-idle, content-fills, tooltip-name, and form-owner.
    assert.equal(byBindingId.get(5)?.skipsInitialNull, true);
    // CustomForm writes `attr:form` on a companion input inside the same component where `form-owner` syncs `form`.
    assert.equal(byBindingId.get(6)?.skipsInitialNull, false);
    // AriaLabel writes `attr:aria-label` on `root`, which `tooltip-name` already claimed.
    assert.equal(byBindingId.get(7)?.skipsInitialNull, false);
});

test("card-header-shown and static ui-card__header--empty claim the header empty-class channel without blocking card body bindings", () => {
    const converters = new ConverterRegistry();
    const cardRoot = withAttributesList(FakeElement.of("ui-card", { [ComponentIdAttribute]: "12" }));
    const header = withAttributesList(FakeElement.of(CardHeaderClass));
    const headerWrap = withAttributesList(FakeElement.of("ui-card__header-main"));
    const headerRegion = withAttributesList(FakeElement.of("ui-text", { [ComponentIdAttribute]: "14" }));
    const headerTitle = withAttributesList(FakeElement.of("ui-text__title"));
    const bodyText = withAttributesList(FakeElement.of("ui-card__body"));

    const footer = withAttributesList(FakeElement.of("ui-card__footer"));

    headerRegion.setAttribute(`${BindingAttributePrefix}title`, "1");
    footer.setAttribute(`${BindingAttributePrefix}header-empty`, "2");
    footer.setAttribute(`${BindingAttributePrefix}body`, "4");
    footer.setAttribute(`${BindingAttributePrefix}header-class`, "3");

    headerRegion.append(headerTitle);
    headerWrap.append(headerRegion);
    header.append(headerWrap);
    cardRoot.append(header, bodyText, footer);

    const metadata = buildMetadata(
        [
            {
                propertyId: "p1",
                propertyName: "Title",
                operations: [
                    { kind: "Text", target: ".ui-text__title" },
                    { kind: "ToggleAttribute", name: "data-ui-text-title", target: "root", condition: "HasText" },
                    { kind: "card-header-shown", target: "root" }
                ]
            },
            {
                propertyId: "p2",
                propertyName: "HeaderEmpty",
                operations: [{ kind: "ToggleClass", name: CardHeaderEmptyClass, target: `.${CardHeaderClass}` }]
            },
            {
                propertyId: "p3",
                propertyName: "HeaderClass",
                operations: [{ kind: "Attribute", name: "class", target: `.${CardHeaderClass}` }]
            },
            {
                propertyId: "p4",
                propertyName: "Body",
                operations: [{ kind: "Text", target: ".ui-card__body" }]
            }
        ],
        [
            itemBinding(1, 14, "p1", "Title"),
            itemBinding(2, 12, "p2", "HeaderEmpty"),
            itemBinding(3, 12, "p3", "HeaderClass"),
            itemBinding(4, 12, "p4", "Body")
        ]
    );

    const plan = compileTemplatePlan(
        real(cardRoot),
        metadata,
        converters,
        id => `[${ComponentIdAttribute}="${id}"]`
    );

    const byBindingId = new Map(plan.entries.map(entry => [entry.bindingId, entry]));

    // `Title` carries `card-header-shown`, so it never skips initial null, and claims `ui-card__header--empty` on `.ui-card__header`.
    assert.equal(byBindingId.get(1)?.skipsInitialNull, false);
    assert.equal(byBindingId.get(2)?.skipsInitialNull, false);
    assert.equal(byBindingId.get(3)?.skipsInitialNull, false);
    assert.equal(byBindingId.get(4)?.skipsInitialNull, true);

    // Also verify pre-painted static `ui-card__header--empty` claims `class:any` before any `card-header-shown` runs.
    const staticCard = withAttributesList(FakeElement.of("ui-card", { [ComponentIdAttribute]: "12" }));
    const staticHeader = withAttributesList(FakeElement.of(`${CardHeaderClass} ${CardHeaderEmptyClass}`));

    staticCard.setAttribute(`${BindingAttributePrefix}header-class`, "3");
    staticCard.append(staticHeader);

    const staticPlan = compileTemplatePlan(
        real(staticCard),
        metadata,
        converters,
        id => `[${ComponentIdAttribute}="${id}"]`
    );

    assert.equal(staticPlan.entries[0]?.skipsInitialNull, false);
});

test("Property zero-overlap applies only to value and checked, while reflected DOM properties claim their channels", () => {
    const converters = new ConverterRegistry();
    const root = withAttributesList(FakeElement.of("ui-field", { [ComponentIdAttribute]: "12" }));
    const input = withAttributesList(FakeElement.of("ui-input", {}, "input"));
    const label = withAttributesList(FakeElement.of("ui-label", {}, "span"));

    input.setAttribute(`${BindingAttributePrefix}value`, "1");
    input.setAttribute(`${BindingAttributePrefix}placeholder`, "2");
    label.setAttribute(`${BindingAttributePrefix}prop-title`, "3");
    label.setAttribute(`${BindingAttributePrefix}attr-title`, "4");
    root.append(input, label);

    const metadata = buildMetadata(
        [
            { propertyId: "p1", propertyName: "Value", operations: [{ kind: "Property", name: "value" }] },
            { propertyId: "p2", propertyName: "Placeholder", operations: [{ kind: "Attribute", name: "placeholder" }] },
            { propertyId: "p3", propertyName: "PropTitle", operations: [{ kind: "Property", name: "title" }] },
            { propertyId: "p4", propertyName: "AttrTitle", operations: [{ kind: "Attribute", name: "title" }] }
        ],
        [
            itemBinding(1, 12, "p1", "Value"),
            itemBinding(2, 12, "p2", "Placeholder"),
            itemBinding(3, 12, "p3", "PropTitle"),
            itemBinding(4, 12, "p4", "AttrTitle")
        ]
    );

    const plan = compileTemplatePlan(
        real(root),
        metadata,
        converters,
        id => `[${ComponentIdAttribute}="${id}"]`
    );

    const byBindingId = new Map(plan.entries.map(entry => [entry.bindingId, entry]));

    assert.equal(byBindingId.get(2)?.skipsInitialNull, true);
    assert.equal(byBindingId.get(4)?.skipsInitialNull, false);
});

test("ItemsTemplateRenderer invalidates cached template plans on registerConverter, registerDomOperation, and rewritePageWords", () => {
    const converters = new ConverterRegistry();
    const operations = new DomOperationRegistry();
    const rowDecorators = new RowDecoratorRegistry();
    const state = new PropertyStateStore();

    const page = withAttributesList(FakeElement.of("page"));
    const itemsHost = withAttributesList(FakeElement.of("ui-items", { [ComponentIdAttribute]: "10" }));
    const templateEl = withAttributesList(FakeElement.of("", { [TemplateAttribute]: "default" }, "template"));
    const content = withAttributesList(FakeElement.of("fragment"));
    const protoRoot = withAttributesList(FakeElement.of("ui-row", { [ComponentIdAttribute]: "12" }));
    const textSpan = withAttributesList(FakeElement.of("ui-row__text"));
    const customSpan = withAttributesList(FakeElement.of("ui-row__custom"));

    protoRoot.setAttribute(`${BindingAttributePrefix}title`, "1");
    protoRoot.setAttribute(`${BindingAttributePrefix}badge`, "2");
    protoRoot.append(textSpan, customSpan);
    content.append(protoRoot);
    attachTemplateContent(templateEl, content);
    itemsHost.append(templateEl);
    page.append(itemsHost);

    const metadata = buildMetadata(
        [
            {
                propertyId: "p1",
                propertyName: "Title",
                translatable: true,
                operations: [{ kind: "Text", target: ".ui-row__text" }]
            },
            {
                propertyId: "p2",
                propertyName: "Badge",
                operations: [{ kind: "Text", target: ".ui-row__custom", converter: "late-badge" }]
            }
        ],
        [
            itemBinding(1, 12, "p1", "Title"),
            itemBinding(2, 12, "p2", "Badge")
        ],
        [
            { componentId: 12, propertyId: "p1", key: "row.default" }
        ]
    );

    const dom = new DomRegistry(real(page));
    const templates = new ItemsTemplateRegistry(dom);
    const renderer = new ItemsTemplateRenderer(metadata, templates, { converters, rowDecorators }, operations, state);

    // 1. Render once before `late-badge` is registered: plan compiles and caches with `skipsInitialNull = true` for null conversion.
    const firstRow = renderer.renderItem(10, { id: "1", title: null, badge: null }, "1");
    assert.ok(firstRow !== null);
    assert.equal(firstRow.querySelector(".ui-row__custom")?.textContent ?? "", "");

    // 2. Registering a converter that turns `null` into `"NONE"` must invalidate the cached plan so `skipsInitialNull` recomputes to `false`.
    converters.register({
        name: "late-badge",
        convert: context => (context.value === null || context.value === undefined ? "NONE" : context.value)
    });

    const secondRow = renderer.renderItem(10, { id: "2", title: null, badge: null }, "2");
    assert.ok(secondRow !== null);
    assert.equal(secondRow.querySelector(".ui-row__custom")?.textContent, "NONE");

    // 3. Rewriting static words inside `<template>.content` populates `.ui-row__text` on the prototype; cached plan must invalidate
    //    so a subsequent row binding `title: null` clears `"Default Title"` instead of skipping initial null.
    clientStrings.useTable({
        language: "en",
        complete: true,
        prefixes: ["row."],
        words: { "row.default": "Default Title" }
    });

    const resolver = new AddressResolver(dom, metadata);
    const patchEngine = new PropertyPatchEngine(resolver, operations, { converters }, state);

    rewritePageWords(real(page), dom, metadata, null, "en", patchEngine, renderer);
    assert.equal(textSpan.textContent, "Default Title");

    const thirdRow = renderer.renderItem(10, { id: "3", title: null, badge: "OK" }, "3");
    assert.ok(thirdRow !== null);
    assert.equal(thirdRow.querySelector(".ui-row__text")?.textContent, "");

    // 4. Overriding a built-in `SafeInitialNullOperations` handler (`"Text"`) must invalidate the plan and run the custom handler on `null`.
    textSpan.textContent = "";
    renderer.invalidateTemplatePlans();
    const fourthRow = renderer.renderItem(10, { id: "4", title: null, badge: "OK" }, "4");
    assert.ok(fourthRow !== null);

    let customTextNullCalls = 0;
    operations.register("Text", context => {
        if (context.value === null || context.value === undefined)
            customTextNullCalls++;
        context.target.textContent = context.value === null || context.value === undefined
            ? "OVERRIDDEN_NULL"
            : String(context.convertedValue ?? "");
    });

    const fifthRow = renderer.renderItem(10, { id: "5", title: null, badge: "OK" }, "5");
    assert.ok(fifthRow !== null);
    assert.ok(customTextNullCalls >= 1);
    assert.equal(fifthRow.querySelector(".ui-row__text")?.textContent, "OVERRIDDEN_NULL");
});
