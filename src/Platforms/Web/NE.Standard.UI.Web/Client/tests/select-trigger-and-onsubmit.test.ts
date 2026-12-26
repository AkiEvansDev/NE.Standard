// Select option style/tooltip mirroring and search debounce reset, plus ValueBindingEngine form-id fallback,
// RadioGroup OnSubmit buffering, packageHeld cleanup, and DomRegistry variant invalidation.

import assert from "node:assert/strict";
import test from "node:test";
import type { MetadataIndex, UICommandRequest } from "../src/metadata/metadata-index.ts";
import { FakeElement, FakeEvent, FakeInput, FakeKeyboardEvent, FakeTextArea, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

const mutationListeners: ((records: MutationRecord[]) => void)[] = [];
const timers = new Map<number, () => void>();
let nextTimer = 1;

Object.defineProperty(FakeElement.prototype, "childNodes", {
    get(this: FakeElement) {
        return this.children;
    }
});

installFakeDom({
    Event: class extends FakeEvent { public constructor(type: string) { super(type); } },
    CSS: { escape: (value: string) => value },
    window: {
        addEventListener: () => undefined,
        removeEventListener: () => undefined,
        setTimeout: (callback: () => void) => {
            const id = nextTimer++;
            timers.set(id, callback);
            return id;
        },
        clearTimeout: (id: number) => {
            timers.delete(id);
        },
        innerWidth: 1024,
        innerHeight: 768
    },
    MutationObserver: class {
        public constructor(callback: (records: MutationRecord[]) => void) {
            mutationListeners.push(callback);
        }

        public observe(): void {
        }

        public disconnect(): void {
        }
    }
});

const { DomRegistry } = await import("../src/addressing/dom-registry.ts");
const { EventPipeline } = await import("../src/events/event-pipeline.ts");
const { EventCatalog } = await import("../src/extensions/events.ts");
const { ValueReaderRegistry } = await import("../src/extensions/value-readers.ts");
const { CommitGate } = await import("../src/interactions/commit-gate.ts");
const { DebouncedCommitEngine } = await import("../src/interactions/debounced-commit-engine.ts");
const { FieldKeysEngine } = await import("../src/interactions/field-keys-engine.ts");
const { resetSearchField } = await import("../src/interactions/select-dom.ts");
const { SelectInteractionEngine } = await import("../src/interactions/select-interaction-engine.ts");
const { ValidationEngine } = await import("../src/interactions/validation-engine.ts");
const { createItemRows } = await import("../src/items/item-rows.ts");
const { ValueChangeDispatcher } = await import("../src/transport/value-change-dispatcher.ts");
const { ValueBindingEngine } = await import("../src/updates/value-binding-engine.ts");

function notifyMutation(target: FakeElement, attributeName: string): void {
    const record = { type: "attributes", target, attributeName, addedNodes: [], removedNodes: [] } as unknown as MutationRecord;

    for (const listener of mutationListeners)
        listener([record]);
}

test("Select mirrors and clears bound option style and data-ui-tooltip on the closed trigger copy", () => {
    const trigger = FakeElement.of("ui-select__trigger", { role: "combobox", tabindex: "0" });
    const optAlpha = FakeElement.of("ui-select__option", {
        "data-ui-key": "alpha",
        style: "color: rgb(0, 110, 100)",
        "data-ui-tooltip": "Primary region"
    }).append(FakeElement.of("ui-text").append("Alpha"));
    const optBeta = FakeElement.of("ui-select__option", { "data-ui-key": "beta" }).append(FakeElement.of("ui-text").append("Beta"));
    const popup = FakeElement.of("ui-select__popup ui-select__list", { role: "listbox" }).append(optAlpha, optBeta);
    const valueInput = Object.assign(new FakeInput("hidden"), { className: "ui-select__value-input", value: "alpha" });
    const select = FakeElement.of("ui-select", {
        "data-ui-id": "1",
        "data-ui-select-value": "alpha",
        "data-ui-select-free-text": ""
    }).append(trigger, popup, valueInput);
    const page = FakeElement.of("page").append(select);

    fakeDocument.body.replaceChildren(page);
    mutationListeners.length = 0;
    new SelectInteractionEngine({ root: real<ParentNode>(page) });

    const content = trigger.querySelector(".ui-select__trigger-content")!;

    assert.equal(content.getAttribute("style"), "display: inline-flex; color: rgb(0, 110, 100)");
    assert.equal(content.getAttribute("data-ui-tooltip"), "Primary region");

    // Live patch updates option style and tooltip in place while closed.
    optAlpha.setAttribute("style", "color: rgb(180, 40, 40); display: none");
    notifyMutation(optAlpha, "style");
    optAlpha.setAttribute("data-ui-tooltip", "Updated tooltip");
    notifyMutation(optAlpha, "data-ui-tooltip");

    const updatedContent = trigger.querySelector(".ui-select__trigger-content")!;

    assert.equal(updatedContent.getAttribute("style"), "display: inline-flex; color: rgb(180, 40, 40)");
    assert.equal(updatedContent.style.display, "inline-flex");
    assert.equal(updatedContent.getAttribute("data-ui-tooltip"), "Updated tooltip");

    // Clearing style/tooltip on the option clears them on the closed trigger copy.
    optAlpha.removeAttribute("style");
    notifyMutation(optAlpha, "style");
    optAlpha.removeAttribute("data-ui-tooltip");
    notifyMutation(optAlpha, "data-ui-tooltip");

    assert.equal(trigger.querySelector(".ui-select__trigger-content")!.getAttribute("style"), null);
    assert.equal(trigger.querySelector(".ui-select__trigger-content")!.getAttribute("data-ui-tooltip"), null);
});

test("resetSearchField drops a pending debounced commit timer so closing and resetting never fires a stale change", () => {
    const page = FakeElement.of("page");
    const searchInput = Object.assign(new FakeInput("search"), { className: "ui-search__input ui-field", value: "ash" });
    const select = FakeElement.of("ui-select ui-search").append(searchInput);
    const changes: string[] = [];

    searchInput.setAttribute("data-ui-input-debounce", "250");
    searchInput.addEventListener("change", () => changes.push(searchInput.value));
    page.append(select);
    fakeDocument.body.replaceChildren(page);
    timers.clear();

    new DebouncedCommitEngine({ root: real<ParentNode>(page) });
    searchInput.dispatchEvent(new FakeEvent("input"));
    assert.equal(timers.size, 1);

    resetSearchField(real<HTMLElement>(select), false);
    assert.equal(timers.size, 0);
    assert.deepEqual(changes, []);
});

test("ValueBindingEngine resolves form-id from the component root, buffers RadioGroup by its root on OnSubmit, and cleans packageHeld", async () => {
    const sent: { componentId: number; value: unknown }[] = [];
    const page = FakeElement.of("page");

    // 1. Inner control without its own data-ui-form-id inherits it from the owning component root.
    const innerInput = new FakeInput("text");
    innerInput.setAttribute("data-ui-bind-value", "11");
    const wrappedField = FakeElement.of("ui-custom-field", { "data-ui-id": "10", "data-ui-form-id": "profile" }).append(innerInput);

    // 2. RadioGroupComponent with checked-radio value kind and form-id on the root, individual radios inside.
    const radioA = Object.assign(new FakeInput("radio"), { value: "starter", checked: true });
    const radioB = Object.assign(new FakeInput("radio"), { value: "pro", checked: false });
    radioA.setAttribute("data-ui-bind-value", "12");
    radioB.setAttribute("data-ui-bind-value", "12");
    const radioGroup = FakeElement.of("ui-radio-group", {
        "data-ui-id": "20",
        "data-ui-value-kind": "checked-radio",
        "data-ui-form-id": "profile",
        "data-ui-radio-bind-value-id": "12"
    }).append(radioA, radioB);
    const baseQuerySelector = radioGroup.querySelector.bind(radioGroup);

    radioGroup.querySelector = (selector: string) => selector === "input[type=\"radio\"]:checked"
        ? ([radioA, radioB].find(radio => radio.checked) ?? null)
        : baseQuerySelector(selector);

    // 3. Package-held editor inside the form.
    const packageEditor = FakeElement.of("ui-graph", {
        "data-ui-id": "30",
        "data-ui-form-id": "profile",
        "data-ui-bind-value": "13"
    });

    page.append(wrappedField, radioGroup, packageEditor);
    fakeDocument.body.replaceChildren(page);

    const dom = new DomRegistry(real<ParentNode>(page));
    const bindings: Record<number, { componentId: number; propertyId: string; mode: "OnSubmit" }> = {
        11: { componentId: 10, propertyId: "f.val", mode: "OnSubmit" },
        12: { componentId: 20, propertyId: "r.val", mode: "OnSubmit" },
        13: { componentId: 30, propertyId: "g.val", mode: "OnSubmit" }
    };
    const readers = new ValueReaderRegistry([{ kind: "graph-doc", read: () => "doc-v2" }]);
    packageEditor.setAttribute("data-ui-value-kind", "graph-doc");

    const engine = new ValueBindingEngine({
        root: real<ParentNode>(page),
        metadata: real({
            getBindingById: (id: number) => bindings[id],
            getPropertyDefinition: (propertyId: string) => ({ propertyId, propertyName: "Value" })
        }),
        dom,
        dispatcher: new ValueChangeDispatcher(real({
            processChangeSetAsync: (request: { updates: { componentId: number; value?: unknown }[] }, before?: () => void) => {
                for (const update of request.updates)
                    sent.push({ componentId: update.componentId, value: update.value });
                before?.();
                return Promise.resolve();
            },
            whenAttached: () => Promise.resolve()
        })),
        valueReaders: readers,
        recordSent: () => undefined
    });

    innerInput.value = "Ada";
    innerInput.dispatchEvent(new FakeEvent("input"));
    innerInput.dispatchEvent(new FakeEvent("change"));

    // User switches radio from "starter" to "pro" and then back to "starter", then to "pro": buffered once on the group root.
    radioA.checked = false;
    radioB.checked = true;
    radioB.dispatchEvent(new FakeEvent("change"));

    engine.hold(real<Element>(packageEditor));
    assert.equal(engine.isPackageHeld(real<Element>(packageEditor)), true);
    assert.equal(engine.isHeld(real<Element>(radioGroup)), true);

    const pressed = engine.pressForm("profile");
    engine.queueFormSubmit("profile", pressed.values);
    await engine.whenSent();
    pressed.close();

    assert.deepEqual(sent, [
        { componentId: 10, value: "Ada" },
        { componentId: 20, value: "pro" },
        { componentId: 30, value: "doc-v2" }
    ]);
    assert.equal(engine.isPackageHeld(real<Element>(packageEditor)), false, "queueFormSubmit clears packageHeld");

    // Re-hold packageEditor and radioGroup, then releaseForm: both release cleanly.
    engine.hold(real<Element>(packageEditor));
    radioB.dispatchEvent(new FakeEvent("change"));
    const released = engine.releaseForm("profile");

    assert.deepEqual(released, [packageEditor, radioGroup]);
    assert.equal(engine.isPackageHeld(real<Element>(packageEditor)), false, "releaseForm clears packageHeld");
});

test("CancelOnEscape clears CommitGate dirty state and uncommitted ValueBindingEngine draft before blur so no change is sent", async () => {
    const sent: unknown[] = [];
    const holder = FakeElement.of("ui-dialog__surface", { tabindex: "-1" });
    const input = new FakeInput("text");
    const wrapper = FakeElement.of("ui-text-input", { "data-ui-id": "50", "data-ui-form-id": "f1" }).append(input);
    const page = FakeElement.of("page").append(holder.append(wrapper));

    input.value = "Initial";
    input.setAttribute("data-ui-bind-value", "51");
    input.setAttribute("data-ui-runs-on-escape", "");
    fakeDocument.body.replaceChildren(page);

    const dom = new DomRegistry(real<ParentNode>(page));
    const gate = new CommitGate({ root: real<ParentNode>(page) });
    const binding = new ValueBindingEngine({
        root: real<ParentNode>(page),
        metadata: real({
            getBindingById: (id: number) => id === 51 ? { componentId: 50, propertyId: "t.val", mode: "TwoWay" } : undefined,
            getPropertyDefinition: (propertyId: string) => ({ propertyId, propertyName: "Value" })
        }),
        dom,
        dispatcher: new ValueChangeDispatcher(real({
            processChangeSetAsync: (request: { updates: { value?: unknown }[] }, before?: () => void) => {
                sent.push(...request.updates.map(update => update.value));
                before?.();
                return Promise.resolve();
            },
            whenAttached: () => Promise.resolve()
        })),
        valueReaders: new ValueReaderRegistry(),
        recordSent: () => undefined
    });

    new FieldKeysEngine({
        root: real<ParentNode>(page),
        discardDraft: field => {
            gate.discard(field);
            binding.cancelEdit(field);
        }
    });

    input.focus();
    input.value = "Initial + draft";
    input.dispatchEvent(new FakeEvent("input"));
    input.dispatchEvent(new FakeKeyboardEvent("Escape", input));
    await Promise.resolve();

    assert.equal(input.value, "Initial");
    assert.deepEqual(sent, []);
    assert.equal(binding.isHeld(real<Element>(input)), false);
});

test("rows.renderVariant invalidates DomRegistry for the row so newly mounted variant components are indexed", async () => {
    const row = FakeElement.of("ui-table__row", { "data-ui-key": "r1" });
    const table = FakeElement.of("ui-table", { "data-ui-id": "1" }).append(row);
    const page = FakeElement.of("page").append(table);

    fakeDocument.body.replaceChildren(page);

    const dom = new DomRegistry(real<ParentNode>(page));
    assert.equal(dom.findComponent(99, ["r1"]), null);

    const rows = createItemRows(
        real({ getVariantTemplate: () => ({}) }),
        real({
            getItemScope: () => ({ item: { id: "r1" } }),
            getAncestorStack: () => [],
            renderFromTemplate: () => FakeElement.of("ui-text-input", { "data-ui-id": "99", "data-ui-pc": "1" })
        }),
        real({ itemsOf: () => null, itemsVersion: () => null }),
        dom
    );

    const variant = rows.renderVariant(real<Element>(row), 1, "edit:name") as unknown as FakeElement;
    row.append(variant);

    assert.equal(dom.findComponent(99, ["r1"]), variant);
});

test("self-submitting component without data-ui-form-id buffers OnSubmit edits, validates Submit rules, and pipelines value ahead of save command", async () => {
    const wireOrder: string[] = [];
    const sentValues: { componentId: number; value: unknown }[] = [];
    const sentCommands: UICommandRequest[] = [];

    const textarea = new FakeTextArea();
    textarea.value = "seed";
    textarea.setAttribute("data-ui-bind-value", "71");
    const editor = FakeElement.of("ui-code-input", { "data-ui-id": "70" }).append(textarea);
    const page = FakeElement.of("page").append(editor);
    fakeDocument.body.replaceChildren(page);

    const submitRules = [{ trigger: "Submit", operator: "Required", severity: "Error", message: "Required" }];
    const dom = new DomRegistry(real<ParentNode>(page));
    const metadata = real<MetadataIndex>({
        getBindingById: (id: number) => id === 71 ? { componentId: 70, propertyId: "c.val", mode: "OnSubmit" } : undefined,
        getBindingByComponentAndPropertyId: () => ({ componentId: 70, propertyId: "c.val", mode: "OnSubmit" }),
        getPropertyDefinition: (propertyId: string) => ({ propertyId, propertyName: "Value" }),
        getEvent: (componentId: number, name: string) => componentId === 70 && name === "code-save" ? { eventId: 700, showsPending: false } : undefined,
        hasServerEvent: (name: string) => name === "code-save",
        hasServerEventForComponent: (name: string, componentId: number) => name === "code-save" && componentId === 70,
        getValidationsForComponent: (componentId: number) => componentId === 70 ? submitRules : [],
        getValidationsAgainst: () => [],
        getValidationTarget: () => undefined
    });
    const readers = new ValueReaderRegistry();
    const binding = new ValueBindingEngine({
        root: real<ParentNode>(page),
        metadata,
        dom,
        dispatcher: new ValueChangeDispatcher(real({
            processChangeSetAsync: (request: { updates: { componentId: number; value?: unknown }[] }, before?: () => void) => {
                for (const update of request.updates) {
                    wireOrder.push(`value:${String(update.value)}`);
                    sentValues.push({ componentId: update.componentId, value: update.value });
                }
                before?.();
                return Promise.resolve();
            },
            whenAttached: () => Promise.resolve()
        })),
        valueReaders: readers,
        recordSent: () => undefined
    });
    const validation = new ValidationEngine({
        root: real<ParentNode>(page),
        metadata,
        dom,
        propertyPatchEngine: real({ applyPropertyValue: () => undefined, addValueChangeHandler: () => undefined }),
        updateProcessor: real({ addValidationHandler: () => undefined }),
        valueReaders: readers
    });
    const catalog = new EventCatalog();
    new EventPipeline({
        root: real<ParentNode>(page),
        metadata,
        dom,
        dispatcher: real({
            isPending: () => false,
            dispatchAsync: (request: UICommandRequest) => {
                wireOrder.push(`cmd:${request.eventId}`);
                sentCommands.push(request);
                return Promise.resolve({ command: { success: true, effects: [] } });
            }
        }),
        interactionEngine: real({
            hasEvent: () => false,
            hasEventForComponent: () => false,
            takesRowEvent: () => false,
            applyEvent: () => undefined
        }),
        eventCatalog: catalog,
        effects: real({ applyAll: () => undefined }),
        validationEngine: validation,
        valueBinding: binding,
        events: [{
            name: "code-save",
            ownTarget: true,
            settlesValue: true,
            submitsForm: true,
            dynamicParameters: () => ["shortcut"]
        }]
    });

    // 1. First keystroke holds the field immediately without FormId, and change buffers without sending.
    textarea.value = "";
    textarea.dispatchEvent(new FakeEvent("input"));
    assert.equal(binding.isHeld(real<Element>(textarea)), true);
    textarea.dispatchEvent(new FakeEvent("change"));
    assert.deepEqual(sentValues, []);

    // 2. Raising code-save while Submit validation fails refuses both value send and save command.
    textarea.dispatchEvent(new FakeEvent("code-save"));
    await new Promise(resolve => setTimeout(resolve, 10));
    assert.equal(sentValues.length, 0);
    assert.equal(sentCommands.length, 0);
    assert.equal(validation.hasComponentError(70, real<Element>(editor)), true);

    // 3. Valid edit buffers until code-save, then flushes ahead of the save command and releases the hold.
    textarea.value = "export const ok = 1;";
    textarea.dispatchEvent(new FakeEvent("input"));
    textarea.dispatchEvent(new FakeEvent("change"));
    assert.equal(sentValues.length, 0);

    textarea.dispatchEvent(new FakeEvent("code-save"));
    await new Promise(resolve => setTimeout(resolve, 10));

    assert.deepEqual(wireOrder, ["value:export const ok = 1;", "cmd:700"]);
    assert.deepEqual(sentValues, [{ componentId: 70, value: "export const ok = 1;" }]);
    assert.equal(sentCommands.length, 1);
    assert.deepEqual(sentCommands[0]?.dynamicParameters, ["shortcut"]);
    assert.deepEqual(sentCommands[0]?.settledComponents, [{ id: 70 }]);
    assert.equal(binding.isHeld(real<Element>(textarea)), false);
});

test("self-submitting component without data-ui-form-id ignores outer/child form ids and handles sequential or typed-over pushes during in-flight save", async () => {
    const sentValues: { componentId: number; value: unknown }[] = [];
    const sentCommands: UICommandRequest[] = [];
    let resolveSaveCommand: (() => void) | null = null;

    const textarea = new FakeTextArea();
    textarea.value = "abc";
    textarea.setAttribute("data-ui-bind-value", "71");

    const childInput = new FakeInput("text");
    childInput.value = "child-draft";
    childInput.setAttribute("data-ui-bind-value", "81");
    childInput.setAttribute("data-ui-form-id", "child-form");
    const childComponent = FakeElement.of("ui-text-input", { "data-ui-id": "80" }).append(childInput);

    const editor = FakeElement.of("ui-code-input", { "data-ui-id": "70" }).append(textarea, childComponent);
    const outerWrapper = FakeElement.of("ui-container", { "data-ui-id": "60", "data-ui-form-id": "outer-form" }).append(editor);
    const page = FakeElement.of("page").append(outerWrapper);
    fakeDocument.body.replaceChildren(page);

    const dom = new DomRegistry(real<ParentNode>(page));
    const metadata = real<MetadataIndex>({
        getBindingById: (id: number) => id === 71
            ? { componentId: 70, propertyId: "c.val", mode: "OnSubmit" }
            : id === 81
                ? { componentId: 80, propertyId: "child.val", mode: "OnSubmit" }
                : undefined,
        getBindingByComponentAndPropertyId: (componentId: number) => componentId === 70
            ? { componentId: 70, propertyId: "c.val", mode: "OnSubmit" }
            : { componentId: 80, propertyId: "child.val", mode: "OnSubmit" },
        getPropertyDefinition: (propertyId: string) => ({ propertyId, propertyName: "Value" }),
        getEvent: (componentId: number, name: string) => componentId === 70 && name === "code-save" ? { eventId: 700, showsPending: false } : undefined,
        hasServerEvent: (name: string) => name === "code-save",
        hasServerEventForComponent: (name: string, componentId: number) => name === "code-save" && componentId === 70,
        getValidationsForComponent: () => [],
        getValidationsAgainst: () => [],
        getValidationTarget: () => undefined
    });
    const readers = new ValueReaderRegistry();
    const binding = new ValueBindingEngine({
        root: real<ParentNode>(page),
        metadata,
        dom,
        dispatcher: new ValueChangeDispatcher(real({
            processChangeSetAsync: (request: { updates: { componentId: number; value?: unknown }[] }, before?: () => void) => {
                for (const update of request.updates)
                    sentValues.push({ componentId: update.componentId, value: update.value });
                before?.();
                return Promise.resolve();
            },
            whenAttached: () => Promise.resolve()
        })),
        valueReaders: readers,
        recordSent: () => undefined
    });
    const catalog = new EventCatalog();
    new EventPipeline({
        root: real<ParentNode>(page),
        metadata,
        dom,
        dispatcher: real({
            isPending: () => false,
            dispatchAsync: (request: UICommandRequest) => {
                sentCommands.push(request);
                return new Promise(resolve => {
                    resolveSaveCommand = () => resolve({ command: { success: true, effects: [] } });
                });
            }
        }),
        interactionEngine: real({
            hasEvent: () => false,
            hasEventForComponent: () => false,
            takesRowEvent: () => false,
            applyEvent: () => undefined
        }),
        eventCatalog: catalog,
        effects: real({ applyAll: () => undefined }),
        valueBinding: binding,
        events: [{
            name: "code-save",
            ownTarget: true,
            settlesValue: true,
            submitsForm: true
        }]
    });

    // Both standalone editor and nested child form field hold buffered OnSubmit edits.
    childInput.dispatchEvent(new FakeEvent("input"));
    childInput.dispatchEvent(new FakeEvent("change"));
    textarea.value = "draft-1";
    textarea.dispatchEvent(new FakeEvent("input"));
    textarea.dispatchEvent(new FakeEvent("change"));

    // 1. Saving editor flushes ONLY editor (70), ignoring outer-form and child-form (80).
    textarea.dispatchEvent(new FakeEvent("code-save"));
    await new Promise(resolve => setTimeout(resolve, 10));

    assert.deepEqual(sentValues, [{ componentId: 70, value: "draft-1" }]);
    assert.equal(binding.isHeld(real<Element>(childInput)), true);
    assert.notEqual(resolveSaveCommand, null);

    // 2. Two consecutive server pushes while code-save is still in flight both land without spurious re-buffering.
    assert.equal(binding.holdsPush(real<Element>(textarea), "step-1"), false);
    textarea.value = "step-1";
    binding.notePushed(real<Element>(textarea));

    assert.equal(binding.holdsPush(real<Element>(textarea), "step-2"), false);
    textarea.value = "step-2";
    binding.notePushed(real<Element>(textarea));
    assert.equal(binding.isHeld(real<Element>(textarea)), false);

    // 3. Typing additional suffix while code-save is still in flight lays a third push under the suffix and buffers the result.
    textarea.focus();
    textarea.value = "step-2 + tail";
    textarea.dispatchEvent(new FakeEvent("input"));
    assert.equal(binding.holdsPush(real<Element>(textarea), "FINAL"), true);
    assert.equal(textarea.value, "FINAL + tail");
    assert.equal(binding.isHeld(real<Element>(textarea)), true);

    resolveSaveCommand!();
    await new Promise(resolve => setTimeout(resolve, 10));
    assert.equal(sentCommands.length, 1);
    assert.equal(sentValues.length, 1);
});
