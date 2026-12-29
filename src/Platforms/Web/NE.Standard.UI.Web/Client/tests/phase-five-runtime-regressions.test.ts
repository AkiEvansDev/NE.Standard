// Regression tests for Batch 5 runtime audit findings:
// - P0-12: Row-scoped ValidationInto isolation and outer summary cleanup on row removal / ValueConflict detachment
// - P1-13: Trap #1 isInert guards on openInlineRename, TabsViewEngine, and TreeEngine
// - P1-14: isInert / isReadOnly guards on ValueBindingEngine.handleClear and InteractionEngine
// - P1-16: Logical-address OnSubmit draft and ValueConflict survival across row DOM replacements + reload conflict isSendDropped
// - P2-06: cropPictureAsync clean cancellation and CropSource release when DialogEngine disposes mid-decode

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeInput, fakeDocument, installFakeDom, real } from "./fake-dom.ts";
import type { CropImaging, CropSource } from "../src/interactions/image-crop-dialog.ts";
import type { MetadataIndex as MetadataIndexType } from "../src/metadata/metadata-index.ts";

class FakeCustomEvent extends FakeEvent {
    public readonly detail: unknown;

    public constructor(type: string, init: { readonly detail?: unknown } = {}) {
        super(type);
        this.detail = init.detail ?? null;
    }
}

class FakeDragEvent extends FakeEvent {
    public readonly dataTransfer = { dropEffect: "move", effectAllowed: "move", setData: (): void => undefined };
    public readonly clientX: number;
    public readonly clientY: number;

    public constructor(type: string, clientX = 0, clientY = 0) {
        super(type);
        this.clientX = clientX;
        this.clientY = clientY;
    }
}

const mutationCallbacks: ((records: readonly MutationRecord[]) => void)[] = [];

installFakeDom({
    Event: FakeEvent,
    CustomEvent: FakeCustomEvent,
    DragEvent: FakeDragEvent,
    window: { addEventListener: () => undefined, removeEventListener: () => undefined, setTimeout, clearTimeout, innerWidth: 1280, innerHeight: 900 },
    getComputedStyle: () => ({ display: "block", visibility: "visible", direction: "ltr", getPropertyValue: () => "" }),
    requestAnimationFrame: (cb: () => void) => {
        cb();
        return 1;
    },
    MutationObserver: class {
        public constructor(callback: (records: readonly MutationRecord[]) => void) {
            mutationCallbacks.push(callback);
        }

        public observe(): void {
        }

        public disconnect(): void {
        }
    }
});

const { DomRegistry } = await import("../src/addressing/dom-registry.ts");
const { EffectRegistry } = await import("../src/effects/effect-registry.ts");
const { ValueReaderRegistry } = await import("../src/extensions/value-readers.ts");
const { DialogEngine } = await import("../src/interactions/dialog-engine.ts");
const { cropPictureAsync } = await import("../src/interactions/image-crop-dialog.ts");
const { openInlineRename } = await import("../src/interactions/inline-rename.ts");
const { InteractionEngine } = await import("../src/interactions/interaction-engine.ts");
const { InteractionEvaluator } = await import("../src/interactions/interaction-evaluator.ts");
const { InteractionIndex } = await import("../src/interactions/interaction-index.ts");
const { TabsViewEngine } = await import("../src/interactions/tabs-view-engine.ts");
const { TreeEngine } = await import("../src/interactions/tree-engine.ts");
const { ValidationEngine } = await import("../src/interactions/validation-engine.ts");
const { ConnectionDropped } = await import("../src/transport/attach-gate.ts");
const { ValueChangeDispatcher } = await import("../src/transport/value-change-dispatcher.ts");
const { ValueBindingEngine } = await import("../src/updates/value-binding-engine.ts");

function notifyRemoved(target: FakeElement, removed: FakeElement): void {
    const record = real<MutationRecord>({ type: "childList", target, addedNodes: [], removedNodes: [removed] });
    for (const cb of mutationCallbacks)
        cb([record]);
}

test("P0-12: ValidationInto scopes row-local targets per row and clears outer static summary when an invalid row is removed", () => {
    const patches: { readonly componentId: number; readonly params: readonly unknown[]; readonly value: unknown }[] = [];

    const rowFieldA = new FakeInput("text");
    rowFieldA.value = "";
    const rowInputRootA = FakeElement.of("ui-text-input", { "data-ui-id": "10", "data-ui-pc": "1" }).append(rowFieldA);
    const rowTargetA = FakeElement.of("ui-text", { "data-ui-id": "11", "data-ui-pc": "1" });
    const rowA = FakeElement.of("ui-items-view__item", { "data-ui-key": "row-a" }).append(rowInputRootA, rowTargetA);

    const rowFieldB = new FakeInput("text");
    rowFieldB.value = "valid";
    const rowInputRootB = FakeElement.of("ui-text-input", { "data-ui-id": "10", "data-ui-pc": "1" }).append(rowFieldB);
    const rowTargetB = FakeElement.of("ui-text", { "data-ui-id": "11", "data-ui-pc": "1" });
    const rowB = FakeElement.of("ui-items-view__item", { "data-ui-key": "row-b" }).append(rowInputRootB, rowTargetB);

    const summaryField = new FakeInput("text");
    summaryField.value = "";
    const summaryInputRoot = FakeElement.of("ui-text-input", { "data-ui-id": "20", "data-ui-pc": "1" }).append(summaryField);
    const summaryRow = FakeElement.of("ui-items-view__item", { "data-ui-key": "sum-1" }).append(summaryInputRoot);

    const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(rowA, rowB, summaryRow);
    const list = FakeElement.of("ui-items-view", { "data-ui-id": "5" }).append(host);
    const outerSummary = FakeElement.of("ui-text", { "data-ui-id": "30", "data-ui-pc": "0" });
    const scope = FakeElement.of("page").append(list, outerSummary);
    fakeDocument.body.replaceChildren(scope);

    const validations = new Map([
        [10, [{ target: { componentId: 10, propertyId: 1 }, operator: "Required" as never, message: { text: "Row field required" }, severity: "Error" as const, trigger: "Change" as const }]],
        [20, [{ target: { componentId: 20, propertyId: 1 }, operator: "Required" as never, message: { text: "Summary row required" }, severity: "Error" as const, trigger: "Change" as const }]]
    ]);
    const targets = new Map([
        [10, { componentId: 10, message: { componentId: 11, propertyId: "title" } }],
        [20, { componentId: 20, message: { componentId: 30, propertyId: "title" } }]
    ]);

    const metadata = real<MetadataIndexType>({
        getValidationsForComponent: (id: number) => validations.get(id) ?? [],
        getValidationsAgainst: () => [],
        getValidationTarget: (id: number) => targets.get(id)
    });

    const dom = new DomRegistry(real<ParentNode>(scope));
    const validation = new ValidationEngine({
        root: real<ParentNode>(scope),
        metadata,
        dom,
        propertyPatchEngine: real({
            addValueChangeHandler: () => () => undefined,
            applyPropertyValue: (target: { componentId: number }, dynamicParameters: readonly unknown[], value: unknown) => {
                patches.push({ componentId: Number(target.componentId), params: dynamicParameters, value });
            }
        }),
        valueReaders: new ValueReaderRegistry()
    });

    assert.equal(validation.refuses(real<Element>(rowFieldA)), true);
    assert.deepEqual(patches, [{ componentId: 11, params: ["row-a"], value: "Row field required" }]);

    patches.length = 0;
    assert.equal(validation.refuses(real<Element>(rowFieldB)), false);
    assert.deepEqual(patches, []);

    patches.length = 0;
    assert.equal(validation.refuses(real<Element>(summaryField)), true);
    assert.deepEqual(patches, [{ componentId: 30, params: [], value: "Summary row required" }]);

    // Removing the invalid row from DOM immediately clears the outer static summary.
    patches.length = 0;
    summaryRow.remove();
    notifyRemoved(host, summaryRow);
    assert.deepEqual(patches, [{ componentId: 30, params: [], value: "" }]);
});

test("P1-13: openInlineRename, TabsViewEngine, and TreeEngine refuse inert/disabled targets without hiding titles", () => {
    const disabledTitle = FakeElement.of("ui-text__title", {}, "span");
    disabledTitle.textContent = "Keep Me Visible";
    const disabledContainer = FakeElement.of("ui-tree-node ui-disabled").append(disabledTitle);
    fakeDocument.body.replaceChildren(disabledContainer);

    assert.equal(openInlineRename({
        container: real<HTMLElement>(disabledContainer),
        title: real<HTMLElement>(disabledTitle),
        className: "ui-tree-node__rename",
        value: "Keep Me Visible",
        commit: () => undefined
    }), false);
    assert.equal(disabledTitle.style.visibility ?? "", "");
    assert.equal(disabledContainer.querySelector(".ui-tree-node__rename"), null);

    // TabsViewEngine refuses context menu opening and RenameItemEffect on a disabled tab item.
    const effects = new EffectRegistry();
    const tabTitle = FakeElement.of("ui-text__title", {}, "span");
    tabTitle.textContent = "Overview";
    const tabLabel = FakeElement.of("ui-tab-item__label", { "data-ui-tab-caption": "Overview" }).append(tabTitle);
    const disabledTab = FakeElement.of("ui-tab-item ui-disabled", { "data-ui-tab-key": "t1" }).append(
        FakeElement.of("ui-tab-item__caption").append(tabLabel)
    );
    const tabRow = FakeElement.of("ui-tabs-view__item", { "data-ui-key": "t1" }).append(disabledTab);
    const tabMenu = FakeElement.of("ui-context-menu", { "data-ui-context-menu": "tab" }).append(
        FakeElement.of("ui-menu").append(FakeElement.of("ui-menu__item-wrapper", { "data-ui-key": "tab:rename" }).append(FakeElement.of("ui-menu-item", {}, "a")))
    );
    const tabsRoot = FakeElement.of("ui-tabs-view", { "data-ui-id": "40", "data-ui-tabs-renamable": "", "data-ui-tab-menu": "rename pin close" }).append(
        FakeElement.of("ui-tabs-view__host", { "data-ui-items-host": "" }).append(tabRow),
        tabMenu
    );

    const treeTitle = FakeElement.of("ui-text__title", {}, "span");
    treeTitle.textContent = "Folder A";
    const treeFace = FakeElement.of("ui-tree-node ui-disabled", { "data-ui-tree-title": "Folder A" }).append(
        FakeElement.of("ui-tree-node__text").append(treeTitle)
    );
    const treeRow = FakeElement.of("ui-tree__row", { "data-ui-key": "n1" }).append(FakeElement.of("ui-tree__node").append(treeFace));
    const treeRoot = FakeElement.of("ui-tree", { "data-ui-id": "41", "data-ui-tree-renamable": "" }).append(
        FakeElement.of("ui-tree__host", { "data-ui-items-host": "" }).append(treeRow)
    );

    const scope = FakeElement.of("page").append(tabsRoot, treeRoot);
    fakeDocument.body.replaceChildren(scope);

    const dom = new DomRegistry(real<ParentNode>(scope));
    new TabsViewEngine({ root: real<ParentNode>(scope), effects });
    new TreeEngine({ root: real<ParentNode>(scope), effects });

    const opening = new FakeCustomEvent("ui-context-menu-opening", { detail: { target: disabledTab } });
    tabMenu.dispatchEvent(opening);
    assert.equal(opening.defaultPrevented, true);

    const originalWarn = console.warn;
    console.warn = () => undefined;

    try {
        effects.apply({ effect: { kind: "RenameItem", target: { id: 40 }, key: "t1" }, dom });
        assert.equal(tabTitle.style.visibility ?? "", "");
        assert.equal(tabsRoot.querySelector(".ui-tab-item__rename"), null);

        effects.apply({ effect: { kind: "RenameItem", target: { id: 41 }, key: "n1" }, dom });
        assert.equal(treeTitle.style.visibility ?? "", "");
        assert.equal(treeRoot.querySelector(".ui-tree-node__rename"), null);
    }
    finally {
        console.warn = originalWarn;
    }
});

test("P1-14: handleClear and InteractionEngine ignore read-only and disabled hidden-input composite controls", async () => {
    for (const blockedClass of ["ui-readonly", "ui-disabled"]) {
        let writeBacks = 0;
        const hiddenInput = new FakeInput("hidden");
        hiddenInput.value = "2026-12-29";
        hiddenInput.setAttribute("data-ui-bind-value", "51");
        const clearBtn = FakeElement.of("ui-field-clear", { "data-ui-clear": "" }, "button");
        const picker = FakeElement.of(`ui-date-input ${blockedClass}`, { "data-ui-id": "50" }).append(hiddenInput, clearBtn);
        const targetBox = FakeElement.of("ui-text", { "data-ui-id": "52" });
        const scope = FakeElement.of("page").append(picker, targetBox);
        fakeDocument.body.replaceChildren(scope);

        const binding51 = { bindingId: 51, componentId: 50, propertyId: "val", mode: "TwoWay" as const };
        const interaction = {
            actionKind: "SetProperty" as const,
            source: { componentId: 50, propertyId: "val" },
            target: { componentId: 52, propertyId: "title" },
            operator: "NotEmpty" as const,
            trueValue: "changed",
            falseValue: "cleared"
        };
        const metadata = real<MetadataIndexType>({
            metadata: { interactions: [interaction] },
            getBindingById: (id: number) => id === 51 ? binding51 : undefined,
            getPropertyDefinition: (propId: string) => ({ propertyId: propId, propertyName: propId === "val" ? "Value" : "Title", operations: [] })
        });
        const dom = new DomRegistry(real<ParentNode>(scope));
        const readers = new ValueReaderRegistry();
        const sent: unknown[] = [];

        new ValueBindingEngine({
            root: real<ParentNode>(scope),
            metadata,
            dom,
            dispatcher: new ValueChangeDispatcher(real({
                processChangeSetAsync: (req: { updates: { value?: unknown }[] }) => {
                    sent.push(...req.updates);
                    return Promise.resolve();
                },
                whenAttached: () => Promise.resolve()
            })),
            valueReaders: readers,
            recordSent: () => undefined
        });

        let patchedTargets = 0;
        new InteractionEngine(
            new InteractionIndex(metadata),
            real({ addValueChangeHandler: () => () => undefined, applyPropertyValue: () => { patchedTargets++; } }),
            new InteractionEvaluator(),
            {
                root: real<ParentNode>(scope),
                effects: new EffectRegistry(),
                dom,
                metadata,
                valueReaders: readers,
                writeBack: () => { writeBacks++; }
            }
        );

        clearBtn.click();
        hiddenInput.dispatchEvent(new FakeEvent("input"));
        hiddenInput.dispatchEvent(new FakeEvent("change"));
        await Promise.resolve();

        assert.equal(hiddenInput.value, "2026-12-29", `${blockedClass} clear must not wipe value`);
        assert.equal(sent.length, 0);
        assert.equal(patchedTargets, 0);
        assert.equal(writeBacks, 0);
    }
});

test("P1-16: OnSubmit drafts and ValueConflict locks survive row DOM replacement and restored conflicts mark isSendDropped", async () => {
    const bindings = new Map([
        [61, { bindingId: 61, componentId: 60, propertyId: "draft", mode: "OnSubmit" as const }],
        [71, { bindingId: 71, componentId: 70, propertyId: "live", mode: "TwoWay" as const }]
    ]);
    const metadata = real<MetadataIndexType>({
        getBindingById: (id: number) => bindings.get(id),
        getPropertyDefinition: (propId: string) => ({ propertyId: propId, propertyName: propId === "draft" ? "Draft" : "Live", operations: [] })
    });

    const makeRow = (draftVal: string, liveVal: string): {
        row: FakeElement;
        draftComp: FakeElement;
        draftInput: FakeInput;
        liveComp: FakeElement;
        liveInput: FakeInput;
    } => {
        const draftInput = new FakeInput("text");
        draftInput.value = draftVal;
        draftInput.setAttribute("data-ui-bind-value", "61");
        const draftComp = FakeElement.of("ui-text-input", { "data-ui-id": "60", "data-ui-pc": "1", "data-ui-form-id": "row-form" }).append(draftInput);

        const liveInput = new FakeInput("text");
        liveInput.value = liveVal;
        liveInput.setAttribute("data-ui-bind-value", "71");
        const liveComp = FakeElement.of("ui-text-input", { "data-ui-id": "70", "data-ui-pc": "1", "data-ui-form-id": "conflict-form" }).append(liveInput);

        const row = FakeElement.of("ui-items-view__item", { "data-ui-key": "r1" }).append(draftComp, liveComp);
        return { row, draftComp, draftInput, liveComp, liveInput };
    };

    const initial = makeRow("server-draft", "v1");
    const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "" }).append(initial.row);
    const list = FakeElement.of("ui-items-view", { "data-ui-id": "59" }).append(host);
    const scope = FakeElement.of("page").append(list);
    fakeDocument.body.replaceChildren(scope);

    const dom = new DomRegistry(real<ParentNode>(scope));
    let serverLiveValue = "v1";
    let dropNext = true;
    const conflictMarks = new Map<Element, boolean>();
    const sentPayloads: unknown[] = [];

    const transport = {
        processChangeSetAsync: (req: { updates: { value?: unknown }[] }) => {
            if (dropNext) {
                dropNext = false;
                serverLiveValue = "other-writer";
                return Promise.reject(new ConnectionDropped(new Error("dropped")));
            }

            sentPayloads.push(...req.updates.map(u => u.value));
            return Promise.resolve();
        },
        whenAttached: () => Promise.resolve()
    };

    const engine = new ValueBindingEngine({
        root: real<ParentNode>(scope),
        metadata,
        dom,
        dispatcher: new ValueChangeDispatcher(real(transport)),
        valueReaders: new ValueReaderRegistry(),
        recordSent: () => undefined,
        readRecorded: () => serverLiveValue,
        markConflict: (comp, flag) => { conflictMarks.set(comp, flag); }
    });

    // 1. Buffer an OnSubmit draft and trigger a ValueConflict on row r1.
    initial.draftInput.value = "unsaved-row-draft";
    initial.draftInput.dispatchEvent(new FakeEvent("input"));
    initial.draftInput.dispatchEvent(new FakeEvent("change"));

    initial.liveInput.value = "my-conflicting-edit";
    initial.liveInput.dispatchEvent(new FakeEvent("change"));
    await new Promise(resolve => setImmediate(resolve));

    assert.equal(engine.conflictedField("conflict-form"), real(initial.liveComp));
    assert.equal(engine.isSendDropped(real(initial.liveComp)), true);

    // 2. Replace row r1's DOM element with a fresh server-rendered row r1 (simulating CollectionChange Replace).
    const replaced = makeRow("server-draft", "other-writer");
    initial.row.remove();
    host.append(replaced.row);
    dom.invalidate(real(host));

    // Rehydration restores the OnSubmit draft text, keeps conflictedField non-null on the new component, and preserves isSendDropped.
    assert.equal(engine.conflictedField("conflict-form"), real(replaced.liveComp));
    assert.equal(replaced.draftInput.value, "unsaved-row-draft");
    assert.equal(replaced.liveInput.value, "my-conflicting-edit");
    assert.equal(conflictMarks.get(real(replaced.liveComp)), true);
    assert.equal(engine.isSendDropped(real(replaced.liveComp)), true);

    // Submitting row-form sends the preserved OnSubmit draft from the replaced row DOM!
    engine.queueFormSubmit("row-form");
    await new Promise(resolve => setImmediate(resolve));
    assert.deepEqual(sentPayloads, ["unsaved-row-draft"]);

    // 2b. Buffer another draft, unmount row r1 (simulating virtualized scroll-out), and verify sibling host forgetRows(999) leaves both intact,
    // unsavedValues() still captures both unmounted entries, and pressForm + queueFormSubmit submits the off-screen draft cleanly.
    replaced.draftInput.value = "offscreen-draft";
    replaced.draftInput.dispatchEvent(new FakeEvent("input"));
    replaced.draftInput.dispatchEvent(new FakeEvent("change"));
    replaced.row.remove();
    dom.invalidate(real(host));

    // Resetting an unrelated sibling host (id 999) must not wipe host 59's off-screen draft or conflict lock.
    engine.forgetRows([], null, 999);
    assert.notEqual(engine.conflictedField("conflict-form"), null);
    assert.deepEqual(
        engine.unsavedValues().map(entry => ({ id: entry.bindingId, keys: entry.dynamicParameters, val: entry.value, conflict: entry.conflicted ?? false })),
        [
            { id: "61", keys: ["r1"], val: "offscreen-draft", conflict: false },
            { id: "71", keys: ["r1"], val: "my-conflicting-edit", conflict: true }
        ]
    );

    sentPayloads.length = 0;
    const pressedOffscreen = engine.pressForm("row-form");
    const submittedOffscreen = engine.queueFormSubmit("row-form", pressedOffscreen.values, undefined, pressedOffscreen.logicalValues);
    pressedOffscreen.close();
    await new Promise(resolve => setImmediate(resolve));
    assert.deepEqual(sentPayloads, ["offscreen-draft"]);
    assert.deepEqual(submittedOffscreen.addresses, [{ id: 60, dynamicParameters: ["r1"] }]);

    // 3. Removing row r1 from its owning host (59) clears the conflict lock completely.
    engine.forgetRows([], ["r1"], 59);
    assert.equal(engine.conflictedField("conflict-form"), null);

    // 4. Reload restoration of a conflicted stash entry marks isSendDropped(component) === true so OnEnter commands are blocked.
    const reloaded = makeRow("server-draft", "other-writer");
    host.append(reloaded.row);
    dom.invalidate(real(host));
    assert.equal(
        engine.restoreUnsaved(
            [{ bindingId: "71", dynamicParameters: ["r1"], value: "stashed-conflict", conflicted: true }],
            (el, _id, val) => {
                (el as unknown as FakeInput).value = String(val);
                return true;
            }
        ),
        1
    );
    assert.equal(engine.isSendDropped(real(reloaded.liveComp)), true);
    assert.equal(engine.conflictedField("conflict-form"), real(reloaded.liveComp));
});

test("P2-06: cropPictureAsync cancels cleanly, releases decoded source, and leaves future crops unblocked when DialogEngine disposes mid-decode", async () => {
    const scope = FakeElement.of("page");
    fakeDocument.body.replaceChildren(scope);

    const leavingDialogs = new DialogEngine({ root: real<ParentNode>(scope) });
    let releasedCount = 0;
    let finishDecode!: (source: CropSource) => void;

    const slowImaging: CropImaging = {
        decodeAsync: () => new Promise<CropSource>(resolve => {
            finishDecode = resolve;
        }),
        paint: () => undefined,
        encodeAsync: () => Promise.resolve(new Blob([new Uint8Array(8)], { type: "image/png" }))
    };

    const pendingCrop = cropPictureAsync(
        leavingDialogs,
        new File([new Uint8Array(16)], "avatar.png", { type: "image/png" }),
        { frame: "circle", size: 128 },
        slowImaging
    );

    // Simulate soft-navigation disposing the outgoing runtime's DialogEngine while decodeAsync is in flight.
    leavingDialogs.dispose();
    finishDecode(real<CropSource>({ width: 400, height: 400, image: {}, release: () => { releasedCount++; } }));

    const outcome = await pendingCrop;
    assert.equal(outcome, "cancelled");
    assert.equal(releasedCount, 1);
    assert.equal(scope.querySelector(".ui-image-crop:not([hidden])"), null);

    // Subsequent crop on the new route's DialogEngine is not stuck behind `session !== null`.
    const arrivingDialogs = new DialogEngine({ root: real<ParentNode>(scope) });
    const immediateImaging: CropImaging = {
        decodeAsync: () => Promise.resolve(null),
        paint: () => undefined,
        encodeAsync: () => Promise.resolve(new Blob())
    };
    const nextOutcome = await cropPictureAsync(
        arrivingDialogs,
        new File([new Uint8Array(4)], "bad.png", { type: "image/png" }),
        { frame: "square", size: 128 },
        immediateImaging
    );
    assert.equal(nextOutcome, "unreadable");
});
