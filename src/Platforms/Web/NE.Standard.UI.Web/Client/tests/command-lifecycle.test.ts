// An event's command is bracketed for interactions by `before-<event>` and `after-<event>` on the component it is declared on, for any
// event and not a click's alone: a submit runs `before-click` once its form has passed its rules and its held values have gone, and
// `after-click` once the answer is applied; a submit its rules refuse runs neither, or a spinner would start that nothing stops.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeInput, fakeDocument, installFakeDom, real } from "./fake-dom.ts";
import type { DomRegistry } from "../src/addressing/dom-registry.ts";
import type { CommandDispatcher } from "../src/transport/command-dispatcher.ts";
import type { EffectRegistry } from "../src/effects/effect-registry.ts";
import type { EventCatalog } from "../src/extensions/events.ts";
import type { InteractionEngine } from "../src/interactions/interaction-engine.ts";
import type { ValidationEngine } from "../src/interactions/validation-engine.ts";
import type { ClientEffect, MetadataIndex, UICommandRequest } from "../src/metadata/metadata-index.ts";
import type { ValueBindingEngine } from "../src/updates/value-binding-engine.ts";

installFakeDom();

const { EventPipeline } = await import("../src/events/event-pipeline.ts");

type Page = {
    /** What happened, in order: the lifecycle interactions run, the held values submitted, the command sent. */
    readonly steps: string[];
    /** Presses the button the way the browser's click reaches the pipeline, and settles once the pipeline is done with it. */
    press(): Promise<void>;
};

/**
 * A component with a command on one event and the interactions bracketing it: a button submitting the form `signup`, which passes its
 * rules or fails them, or a field submitting nothing.
 */
function createPage(eventName: string, form: "passes" | "fails" | "none", rowsOwn = false): Page {
    const steps: string[] = [];
    const listeners = new Map<string, (domEvent: Event) => void>();
    const formPasses = form !== "fails";
    const button = form === "none" ? FakeElement.of("ui-search", { "data-ui-id": "1" }) : FakeElement.of("ui-button", { "data-ui-id": "1", "data-ui-submit-form-id": "signup" });
    let settle: () => void = () => undefined;

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(button);

    // Before and after the command, the whole of what this page's interactions watch.
    const lifecycle = new Set([`before-${eventName}`, `after-${eventName}`]);

    new EventPipeline({
        root: real<ParentNode>({ addEventListener: (type: string, listener: (domEvent: Event) => void) => listeners.set(type, listener) }),
        metadata: real<MetadataIndex>({
            hasServerEvent: (name: string) => name === eventName,
            hasServerEventForComponent: (name: string, componentId: number) => name === eventName && componentId === 1,
            getEvent: (componentId: number, name: string) => componentId === 1 && name === eventName ? { eventId: 7 } : undefined
        }),
        dom: real({
            resolveNearestComponent: (start: FakeElement) => {
                const element = start.closest("[data-ui-id]");

                return element === null ? null : { element, componentId: Number(element.getAttribute("data-ui-id")), dynamicParameters: [] };
            }
        }),
        dispatcher: real<CommandDispatcher>({
            isPending: () => false,
            dispatchAsync: () => {
                steps.push("command");

                return Promise.resolve({ command: { success: true } });
            }
        }),
        interactionEngine: real<InteractionEngine>({
            hasEvent: (name: string) => lifecycle.has(name),
            hasEventForComponent: (name: string, componentId: number) => lifecycle.has(name) && componentId === 1,
            takesRowEvent: () => rowsOwn,
            applyEvent: (context: { readonly name: string }) => {
                steps.push(context.name);

                if (context.name.startsWith("after-") || (rowsOwn && context.name === eventName))
                    settle();
            }
        }),
        eventCatalog: real<EventCatalog>({ get: () => undefined, register: () => undefined }),
        effects: real<EffectRegistry>({ applyAll: () => undefined }),
        events: [{ name: eventName }],
        validationEngine: real<ValidationEngine>({
            runSubmitValidation: (formId: string) => formId === "signup" && formPasses,
            hasFormError: () => false,
            // Asked after a refused submit, and after an answered one too, for a field the server's answer marked.
            focusFirstInvalid: () => {
                steps.push("focus-error");

                if (!formPasses)
                    settle();

                return false;
            },
            isRefused: () => false
        }),
        valueBinding: real<ValueBindingEngine>({
            whenSent: () => Promise.resolve(),
            whenSettled: () => Promise.resolve(),
            isSendDropped: () => false,
            batch: <T>(work: () => T) => work(),
            pressForm: () => ({ values: new Map(), close: () => undefined }),
            conflictedField: () => null,
            queueFormSubmit: () => {
                steps.push("held-values");

                return { components: [], addresses: [] };
            }
        })
    });

    return {
        steps,
        press: () => {
            const done = new Promise<void>(resolve => {
                settle = resolve;
            });
            const domEvent = new FakeEvent(eventName);

            domEvent.target = button;
            listeners.get(eventName)?.(real<Event>(domEvent));

            return done;
        }
    };
}

test("a submit runs its before once the form passed and its values went, and its after once the answer landed", async () => {
    const page = createPage("click", "passes");

    await page.press();

    assert.deepEqual(page.steps.slice(0, 4), ["held-values", "before-click", "command", "after-click"]);
});

test("a submit its form's rules refuse runs neither its before nor its after", async () => {
    const page = createPage("click", "fails");

    await page.press();

    assert.deepEqual(page.steps, ["focus-error"]);
});

test("an event that is no click brackets its own command the same way", async () => {
    const page = createPage("search", "none");

    await page.press();

    assert.deepEqual(page.steps, ["before-search", "command", "after-search"]);
});

test("a row's own effect runs in place of the command, nothing sent and no before or after", async () => {
    const page = createPage("click", "none", true);

    await page.press();

    assert.deepEqual(page.steps, ["click"]);
});

test("a value-settling event pipelines behind whenSent without waiting for whenSettled, and stops if locally or server-refused", async () => {
    const steps: string[] = [];
    const listeners = new Map<string, (domEvent: Event) => void>();
    const field = FakeElement.of("ui-text-input", { "data-ui-id": "1" });
    let locallyRefused = false;
    let serverRefused = false;
    let releaseSent: () => void = () => undefined;
    let settledNeverResolved = false;

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(field);

    new EventPipeline({
        root: real<ParentNode>({ addEventListener: (type: string, listener: (domEvent: Event) => void) => listeners.set(type, listener) }),
        metadata: real<MetadataIndex>({
            hasServerEvent: (name: string) => name === "change",
            hasServerEventForComponent: (name: string, componentId: number) => name === "change" && componentId === 1,
            getEvent: (componentId: number, name: string) => componentId === 1 && name === "change" ? { eventId: 9 } : undefined
        }),
        dom: real({
            resolveNearestComponent: (start: FakeElement) => {
                const element = start.closest("[data-ui-id]");

                return element === null ? null : { element, componentId: Number(element.getAttribute("data-ui-id")), dynamicParameters: [] };
            }
        }),
        dispatcher: real<CommandDispatcher>({
            isPending: () => false,
            dispatchAsync: (request: UICommandRequest) => {
                steps.push(`dispatch:${request.settlesValue === true}`);

                return Promise.resolve(serverRefused
                    ? { command: { success: true, effects: [{ kind: "OpenDialog", dialogKey: "card" }] }, refused: true }
                    : { command: { success: true, effects: [{ kind: "OpenDialog", dialogKey: "card" }] } });
            }
        }),
        interactionEngine: real<InteractionEngine>({
            hasEvent: (name: string) => name === "before-change" || name === "after-change",
            hasEventForComponent: (name: string, componentId: number) => (name === "before-change" || name === "after-change") && componentId === 1,
            takesRowEvent: () => false,
            applyEvent: (context: { readonly name: string }) => {
                steps.push(context.name);
            }
        }),
        eventCatalog: real<EventCatalog>({ get: () => undefined, register: () => undefined }),
        effects: real<EffectRegistry>({
            applyAll: (effects: readonly ClientEffect[] | undefined) => {
                if ((effects?.length ?? 0) > 0)
                    steps.push("effects");
            }
        }),
        events: [{ name: "change" }],
        validationEngine: real<ValidationEngine>({
            runSubmitValidation: () => true,
            focusFirstInvalid: () => false,
            isRefused: () => locallyRefused
        }),
        valueBinding: real<ValueBindingEngine>({
            whenSent: () => new Promise<void>(resolve => {
                steps.push("whenSent");
                releaseSent = resolve;
            }),
            whenSettled: () => new Promise<void>(() => {
                settledNeverResolved = true;
            }),
            isSendDropped: () => false,
            pressForm: () => null,
            conflictedField: () => null
        })
    });

    const fireChange = async (): Promise<void> => {
        const domEvent = new FakeEvent("change");

        domEvent.target = field;
        listeners.get("change")?.(real<Event>(domEvent));
        await new Promise(resolve => setImmediate(resolve));
    };

    // 1. Valid value: dispatches right after whenSent() in one round trip, never awaiting whenSettled().
    const first = fireChange();
    await new Promise(resolve => setImmediate(resolve));
    assert.deepEqual(steps, ["whenSent"]);
    releaseSent();
    await first;
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(settledNeverResolved, false);
    assert.deepEqual(steps, ["whenSent", "before-change", "dispatch:true", "effects", "after-change"]);

    // 2. Client bound refusal: stops immediately with zero network send and no before-change spinner.
    steps.length = 0;
    locallyRefused = true;
    await fireChange();
    assert.deepEqual(steps, []);

    // 3. Server write refusal: runs after-change cleanup and skips command effects.
    locallyRefused = false;
    serverRefused = true;
    const third = fireChange();
    await new Promise(resolve => setImmediate(resolve));
    releaseSent();
    await third;
    await new Promise(resolve => setImmediate(resolve));
    assert.deepEqual(steps, ["whenSent", "before-change", "dispatch:true", "after-change"]);
});

test("a buffered form submit batches multiple fields into one change set and pipelines the command in one round trip", async () => {
    const { ValueBindingEngine } = await import("../src/updates/value-binding-engine.ts");
    const { ValueChangeDispatcher } = await import("../src/transport/value-change-dispatcher.ts");
    const { ValueReaderRegistry } = await import("../src/extensions/value-readers.ts");

    const steps: string[] = [];
    const listeners = new Map<string, (domEvent: Event) => void>();
    const batches: { componentId: number; value?: unknown }[][] = [];
    const changeSetResolvers: (() => void)[] = [];
    let commandRequests: UICommandRequest[] = [];
    let serverRefused = false;

    const firstInput = new FakeInput("text");
    firstInput.setAttribute("data-ui-form-id", "profile");
    firstInput.setAttribute("data-ui-bind-value", "101");
    firstInput.value = "Ada";
    const firstField = FakeElement.of("ui-text-input", { "data-ui-id": "10" }).append(firstInput);
    const secondInput = new FakeInput("text");
    secondInput.setAttribute("data-ui-form-id", "profile");
    secondInput.setAttribute("data-ui-bind-value", "102");
    secondInput.value = "2026-12-15";
    const secondField = FakeElement.of("ui-date-input", { "data-ui-id": "20" }).append(secondInput);
    const submit = FakeElement.of("ui-button", { "data-ui-id": "30", "data-ui-submit-form-id": "profile" }, "button");

    fakeDocument.body.replaceChildren(firstField, secondField, submit);

    const metadata = real<MetadataIndex>({
        hasServerEvent: (name: string) => name === "click",
        hasServerEventForComponent: (name: string, componentId: number) => name === "click" && componentId === 30,
        getEvent: (componentId: number, name: string) => (componentId === 30 && name === "click" ? { eventId: 77 } : undefined),
        getBindingById: (id: number) => {
            if (id === 101)
                return { componentId: 10, propertyId: "p1", mode: "OnSubmit" };

            return id === 102 ? { componentId: 20, propertyId: "p2", mode: "OnSubmit" } : undefined;
        },
        getPropertyDefinition: () => ({ propertyId: "p", propertyName: "Value" })
    });
    const dom = real<DomRegistry>({
        resolveNearestComponent: (start: Element) => {
            const element = (start as unknown as FakeElement).closest("[data-ui-id]");

            return element === null ? null : { element: real<Element>(element), componentId: Number(element.getAttribute("data-ui-id")), dynamicParameters: [] };
        }
    });
    const valueBinding = new ValueBindingEngine({
        root: real(fakeDocument.body),
        metadata,
        dom,
        dispatcher: new ValueChangeDispatcher(real({
            processChangeSetAsync: (request: { updates: { componentId: number; value?: unknown }[] }, before?: () => void) => {
                batches.push(request.updates.map(update => ({ componentId: update.componentId, value: update.value })));
                steps.push(`changeset:${request.updates.length}`);

                return new Promise<void>(resolve => changeSetResolvers.push(() => {
                    before?.();
                    resolve();
                }));
            },
            whenAttached: () => Promise.resolve()
        })),
        valueReaders: new ValueReaderRegistry(),
        recordSent: () => undefined
    });

    new EventPipeline({
        root: real<ParentNode>({ addEventListener: (type: string, listener: (domEvent: Event) => void) => listeners.set(type, listener) }),
        metadata,
        dom,
        dispatcher: real<CommandDispatcher>({
            isPending: () => false,
            dispatchAsync: (request: UICommandRequest) => {
                commandRequests.push(request);
                steps.push("command");

                return Promise.resolve(serverRefused
                    ? { command: { success: true, effects: [{ kind: "CloseDialog", dialogKey: "profile" }] }, refused: true }
                    : { command: { success: true, effects: [{ kind: "CloseDialog", dialogKey: "profile" }] } });
            }
        }),
        interactionEngine: real<InteractionEngine>({
            hasEvent: () => true,
            hasEventForComponent: (_name: string, componentId: number) => componentId === 30,
            takesRowEvent: () => false,
            applyEvent: (context: { readonly name: string }) => {
                steps.push(context.name);
            }
        }),
        eventCatalog: real<EventCatalog>({ get: () => undefined, register: () => undefined }),
        effects: real<EffectRegistry>({
            applyAll: (effects: readonly ClientEffect[] | undefined) => {
                if ((effects?.length ?? 0) > 0)
                    steps.push("effects");
            }
        }),
        events: [{ name: "click" }],
        validationEngine: real<ValidationEngine>({
            runSubmitValidation: () => true,
            hasFormError: () => false,
            focusFirstInvalid: () => {
                steps.push("focus-invalid");
                return false;
            },
            isRefused: () => false
        }),
        valueBinding
    });

    firstInput.dispatchEvent(new FakeEvent("input"));
    firstInput.dispatchEvent(new FakeEvent("change"));
    secondInput.dispatchEvent(new FakeEvent("input"));
    secondInput.dispatchEvent(new FakeEvent("change"));

    const clickEvent = new FakeEvent("click");
    clickEvent.target = submit;
    listeners.get("click")?.(real<Event>(clickEvent));
    await new Promise(resolve => setImmediate(resolve));
    await new Promise(resolve => setImmediate(resolve));

    // Both buffered fields leave in ONE ProcessChangeSet message, and ExecuteCommand is already dispatched before ProcessChangeSet resolves!
    assert.equal(batches.length, 1);
    assert.deepEqual(batches[0], [{ componentId: 10, value: "Ada" }, { componentId: 20, value: "2026-12-15" }]);
    assert.equal(commandRequests.length, 1);
    assert.deepEqual(commandRequests[0].settledComponents, [{ id: 10 }, { id: 20 }]);
    assert.deepEqual(steps, ["changeset:2", "before-click", "command", "effects", "after-click", "focus-invalid"]);

    changeSetResolvers.shift()?.();
    await new Promise(resolve => setImmediate(resolve));

    // When the server refuses one of the pipelined form writes (`refused: true`), effects are skipped and focusFirstInvalid runs.
    steps.length = 0;
    batches.length = 0;
    commandRequests = [];
    serverRefused = true;
    secondInput.value = "bad-date";
    secondInput.dispatchEvent(new FakeEvent("input"));
    secondInput.dispatchEvent(new FakeEvent("change"));

    const refusedClick = new FakeEvent("click");
    refusedClick.target = submit;
    listeners.get("click")?.(real<Event>(refusedClick));
    await new Promise(resolve => setImmediate(resolve));
    await new Promise(resolve => setImmediate(resolve));

    assert.equal(commandRequests.length, 1);
    assert.deepEqual(commandRequests[0].settledComponents, [{ id: 20 }]);
    assert.deepEqual(steps, ["changeset:1", "before-click", "command", "after-click", "focus-invalid"]);
    changeSetResolvers.shift()?.();
});
