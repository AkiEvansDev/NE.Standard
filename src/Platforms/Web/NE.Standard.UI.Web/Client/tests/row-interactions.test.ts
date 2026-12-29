// A row's own effect (`OnItemClick(key, effect)`): a menu entry's press runs its effect on the page, in place of the command the
// entries' template runs for every other entry; an entry with a key the effect does not name keeps the command, and a key sent as a
// number is the same row as its digits read off the DOM.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, installFakeDom, real } from "./fake-dom.ts";

installFakeDom();

const { InteractionEngine } = await import("../src/interactions/interaction-engine.ts");

function engineWith(interactions: readonly unknown[], applied: unknown[]) {
    return new InteractionEngine(
        real({ getEventInteractions: () => interactions }),
        real({ addValueChangeHandler: () => undefined }),
        real({ matches: () => true }),
        {
            root: real<ParentNode>(new FakeElement()),
            effects: real({ apply: (context: { effect: { kind: string } }) => applied.push(context.effect.kind) }),
            dom: real({ findComponent: () => null }),
            metadata: real({ getBindingById: () => undefined }),
            valueReaders: real({ readBound: () => undefined })
        }
    );
}

const copy = { actionKind: "Effect", sourceEvent: { componentId: 3, eventName: "click", rowKey: "copy" }, effect: { kind: "CopyToClipboard", text: "x" } };
const toast = { actionKind: "Effect", sourceEvent: { componentId: 3, eventName: "click", rowKey: "copy" }, effect: { kind: "ShowNotification", message: { text: "Copied." } } };
const any = { actionKind: "Effect", sourceEvent: { componentId: 3, eventName: "click" }, effect: { kind: "Focus", target: { id: 9 } } };

test("the named entry's press is the row's own, every effect named for it runs, and an effect naming no row runs for any", () => {
    const applied: unknown[] = [];
    const engine = engineWith([copy, toast, any], applied);

    assert.equal(engine.takesRowEvent("click", 3, ["m1", "copy"]), true);

    engine.applyEvent({ name: "click", componentId: 3, dynamicParameters: ["m1", "copy"], domEvent: real<Event>(new Event("click")) });

    assert.deepEqual(applied, ["CopyToClipboard", "ShowNotification", "Focus"]);
});

test("another entry's press keeps its command and runs none of the named entry's effects", () => {
    const applied: unknown[] = [];
    const engine = engineWith([copy, toast], applied);

    assert.equal(engine.takesRowEvent("click", 3, ["m1", "delete"]), false);

    engine.applyEvent({ name: "click", componentId: 3, dynamicParameters: ["m1", "delete"], domEvent: real<Event>(new Event("click")) });

    assert.deepEqual(applied, []);
});

test("a key sent as a number names the row its digits name", () => {
    const engine = engineWith([{ ...copy, sourceEvent: { componentId: 3, eventName: "click", rowKey: "42" } }], []);

    assert.equal(engine.takesRowEvent("click", 3, [42]), true);
    assert.equal(engine.takesRowEvent("click", 3, []), false);
});

test("an interaction naming a submenu's key matches every sub-entry inside it", () => {
    const applied: unknown[] = [];
    const submenuEffect = { actionKind: "Effect", sourceEvent: { componentId: 3, eventName: "click", rowKey: "phrases" }, effect: { kind: "InsertText", target: { id: 9 }, itemValue: true } };
    const engine = engineWith([submenuEffect], applied);

    assert.equal(engine.takesRowEvent("click", 3, ["phrases", "phrase:0"]), true);
    assert.equal(engine.takesRowEvent("click", 3, ["other", "phrase:0"]), false);

    engine.applyEvent({ name: "click", componentId: 3, dynamicParameters: ["phrases", "phrase:0"], domEvent: real<Event>(new Event("click")) });

    assert.deepEqual(applied, ["InsertText"]);
});

test("cross-list interactions fail closed instead of targeting a sibling list's first row or echoing wrong host keys", () => {
    const sourceBtn = FakeElement.of("ui-button", { "data-ui-id": "11", "data-ui-pc": "1" }, "button");
    const rowA = FakeElement.of("ui-items-view__item", { "data-ui-key": "a1" }).append(sourceBtn);
    const hostA = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(rowA);
    const listA = FakeElement.of("ui-items-view", { "data-ui-id": "100" }).append(hostA);

    const targetField = FakeElement.of("ui-text-input", { "data-ui-id": "22", "data-ui-pc": "1" });
    const rowB = FakeElement.of("ui-items-view__item", { "data-ui-key": "b1" }).append(targetField);
    const hostB = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(rowB);
    const listB = FakeElement.of("ui-items-view", { "data-ui-id": "200" }).append(hostB);

    const root = FakeElement.of("page").append(listA, listB);
    const receivedTargets: unknown[] = [];
    const writeBacks: unknown[] = [];

    const interactions = [
        { actionKind: "Effect", sourceEvent: { componentId: 11, eventName: "click" }, effect: { kind: "Focus", target: { id: 22 } } },
        { actionKind: "SetProperty", sourceEvent: { componentId: 11, eventName: "click" }, target: { componentId: 33, propertyId: "Visible", dynamicParameterComponentIds: [200] } }
    ];

    const engine = new InteractionEngine(
        real({ getEventInteractions: () => interactions }),
        real({ addValueChangeHandler: () => undefined, applyPropertyValue: () => undefined }),
        real({ matches: () => true, evaluate: () => true }),
        {
            root: real<ParentNode>(root),
            effects: real({ apply: (context: { effect: { target?: unknown } }) => receivedTargets.push(context.effect.target) }),
            dom: real({ findComponent: (id: number) => (id === 22 ? real<Element>(targetField) : id === 11 ? real<Element>(sourceBtn) : null) }),
            metadata: real({ getBindingById: () => undefined }),
            valueReaders: real({ readBound: () => undefined }),
            writeBack: (_target, params) => writeBacks.push(params)
        }
    );

    const click = new FakeEvent("click");
    click.target = sourceBtn;
    engine.applyEvent({ name: "click", componentId: 11, dynamicParameters: ["a1"], domEvent: real<Event>(click) });

    assert.deepEqual(receivedTargets, [{ id: 0 }]);
    assert.deepEqual(writeBacks, []);
});
