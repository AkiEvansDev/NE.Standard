// Batch 5 regression tests: conditional `TreeEngine.layout` DOM writes, forced-reflow elimination in `ItemsWindowEngine`,
// `ItemsVirtualizationEngine` (`measureVirtualRows` + `remeasured`), and `TableColumnsEngine.pin`, plus `ItemsTemplateRenderer`
// `CompiledTemplatePlan` child-index resolution before `fillRow` and strict 8-operation `null` initial clone skip rules.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeInput, fakeDocument, installFakeDom, real } from "./fake-dom.ts";
import type { ItemsVirtualizationEngineOptions } from "../src/items/items-virtualization-engine.ts";
import type { WebUIMetadata } from "../src/metadata/metadata-index.ts";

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

function withAttributesList<TElement extends FakeElement>(element: TElement): TElement {
    if ("childNodes" in element) {
        for (const child of element.children)
            withAttributesList(child);

        return element;
    }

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
    Object.defineProperty(element, "childNodes", { get: () => element.children });

    const baseClone = element.cloneNode.bind(element);
    element.cloneNode = (deep?: boolean): FakeElement => withAttributesList(baseClone(deep));

    for (const child of element.children)
        withAttributesList(child);

    return element;
}

let computedRowGap = "0px";
let getComputedStyleReads = 0;
const mutationObservers: ((records: readonly MutationRecord[]) => void)[] = [];

installFakeDom({
    NodeFilter: { SHOW_ELEMENT: 1 },
    MutationObserver: class {
        public constructor(callback: (records: readonly MutationRecord[]) => void) {
            mutationObservers.push(callback);
        }

        public observe(): void {
        }

        public disconnect(): void {
        }

        public takeRecords(): MutationRecord[] {
            return [];
        }
    },
    matchMedia: () => ({ matches: true }),
    window: {
        addEventListener: () => undefined,
        setTimeout,
        clearTimeout,
        requestAnimationFrame: () => 0,
        localStorage: {
            getItem: () => null,
            setItem: () => undefined,
            removeItem: () => undefined
        }
    },
    getComputedStyle: () => {
        getComputedStyleReads++;
        return {
            rowGap: computedRowGap,
            columnGap: "0px",
            paddingTop: "0px",
            paddingLeft: "0px",
            paddingRight: "0px",
            gridTemplateColumns: "120px 200px",
            getPropertyValue: (name: string) => name === "--ui-window-look" ? "skeleton" : ""
        };
    }
});
Object.assign(fakeDocument, { createTreeWalker });

const { TreeNodeClass, TreeNodeTextClass, TreeNodeToggleClass, TreeNodeWrapperClass, TreeRootClass, TreeRowClass } = await import("../src/addressing/dom-attributes.ts");
const { DomRegistry } = await import("../src/addressing/dom-registry.ts");
const { letGoOfRow, revealItem } = await import("../src/addressing/item-reveal.ts");
const { ConverterRegistry } = await import("../src/extensions/converters.ts");
const { pinTableColumns } = await import("../src/interactions/table-column-layout.ts");
const { TreeEngine } = await import("../src/interactions/tree-engine.ts");
const { compileBindingTemplate, evaluateCompiledBindingTemplate, onNotCarried } = await import("../src/items/binding-template-evaluator.ts");
const { ItemsTemplateRegistry } = await import("../src/items/items-template-registry.ts");
const { ItemsTemplateRenderer } = await import("../src/items/items-template-renderer.ts");
const { ItemsVirtualizationEngine } = await import("../src/items/items-virtualization-engine.ts");
const { ItemsWindowEngine } = await import("../src/items/items-window-engine.ts");
const { MetadataIndex } = await import("../src/metadata/metadata-index.ts");
const { PropertyStateStore } = await import("../src/state/property-state-store.ts");
const { DomOperationRegistry } = await import("../src/updates/dom-operation-registry.ts");

test("TreeEngine.layout skips redundant attribute, style, and draggable writes on unchanged rows when folding and unfolding", () => {
    const folderText = FakeElement.of(TreeNodeTextClass);
    const folderToggle = FakeElement.of(TreeNodeToggleClass, {}, "button");
    const folder = FakeElement.of(TreeRowClass, { "data-ui-key": "folder" })
        .append(FakeElement.of(TreeNodeClass, { "data-ui-tree-expanded": "" }).append(folderToggle, folderText));
    const child = FakeElement.of(TreeRowClass, { "data-ui-key": "child" })
        .append(FakeElement.of(TreeNodeClass, { "data-ui-tree-parent": "folder" }).append(FakeElement.of(TreeNodeTextClass)));
    const sibling = FakeElement.of(TreeRowClass, { "data-ui-key": "sibling" })
        .append(FakeElement.of(TreeNodeClass).append(FakeElement.of(TreeNodeTextClass)));
    const host = FakeElement.of("ui-tree__host", { "data-ui-items-host": "" }).append(folder, child, sibling);
    const tree = FakeElement.of(TreeRootClass, { "data-ui-id": "10" }).append(host);

    fakeDocument.body.replaceChildren(tree);
    const engine = new TreeEngine({ root: real<ParentNode>(fakeDocument.body) });

    let siblingMutations = 0;
    let folderStyleOrDraggableWrites = 0;
    let draggableWrites = 0;

    const instrumentRow = (row: FakeElement, onMutate: () => void): void => {
        const baseSetAttr = row.setAttribute.bind(row);
        const baseRemoveAttr = row.removeAttribute.bind(row);
        const baseSetProp = row.style.setProperty as (name: string, value: string) => void;
        let currentDraggable = Boolean((row as unknown as { draggable?: boolean }).draggable);

        row.setAttribute = (name: string, value: string): void => {
            onMutate();
            baseSetAttr(name, value);
        };
        row.removeAttribute = (name: string): void => {
            onMutate();
            baseRemoveAttr(name);
        };
        row.style.setProperty = function (name: string, value: string): void {
            onMutate();
            baseSetProp.call(row.style, name, value);
        };
        Object.defineProperty(row, "draggable", {
            get: () => currentDraggable,
            set: (next: boolean) => {
                draggableWrites++;
                onMutate();
                currentDraggable = next;
            },
            configurable: true
        });
    };

    instrumentRow(sibling, () => siblingMutations++);

    const baseFolderSetProp = folder.style.setProperty as (name: string, value: string) => void;
    folder.style.setProperty = function (name: string, value: string): void {
        folderStyleOrDraggableWrites++;
        baseFolderSetProp.call(folder.style, name, value);
    };
    let folderDraggable = Boolean((folder as unknown as { draggable?: boolean }).draggable);
    Object.defineProperty(folder, "draggable", {
        get: () => folderDraggable,
        set: (next: boolean) => {
            folderStyleOrDraggableWrites++;
            draggableWrites++;
            folderDraggable = next;
        },
        configurable: true
    });

    // Fold and unfold `folder` via two chevron clicks.
    folderToggle.dispatchEvent(new FakeEvent("click"));
    assert.equal(folder.getAttribute("aria-expanded"), "false");
    assert.equal(child.classList.contains("ui-tree__row--folded"), true);

    folderToggle.dispatchEvent(new FakeEvent("click"));
    assert.equal(folder.getAttribute("aria-expanded"), "true");
    assert.equal(child.classList.contains("ui-tree__row--folded"), false);

    assert.equal(siblingMutations, 0, "unrelated sibling row suffered zero DOM writes across fold/unfold");
    assert.equal(folderStyleOrDraggableWrites, 0, "folder row skipped unchanged --ui-tree-depth and draggable writes");
    assert.equal(draggableWrites, 0, "unchanged row.draggable setter was never invoked");

    engine.dispose();
});

test("pinTableColumns fast-returns with zero computed-style reads when a table has zero pinned columns", () => {
    const header = FakeElement.of("ui-table__header").append(
        FakeElement.of("ui-table__header-cell"),
        FakeElement.of("ui-table__header-cell")
    );
    const scroll = FakeElement.of("ui-table__scroll").append(header);
    const table = FakeElement.of("ui-table").append(scroll);

    getComputedStyleReads = 0;
    pinTableColumns(real<HTMLElement>(table));

    assert.equal(getComputedStyleReads, 0, "unpinned table skipped trackSizes getComputedStyle read");
});

test("ItemsWindowEngine orders stampRowIndices after geometry reads, computes keepShownRow from ΔTopSpacer + rowGap without post-write reflow, and skips redundant finally layout when PendingSpacer is absent", async () => {
    computedRowGap = "8px";

    try {
        const events: string[] = [];
        const host = FakeElement.of("ui-items-view__host", {
            "data-ui-items-host": "",
            "data-ui-host-mode": "windowed",
            "data-ui-window-size": "4",
            "data-ui-window-offset": "0",
            "data-ui-window-total": "100",
            "data-ui-window-more-after": "true"
        });

        const makeRow = (key: string, top: number, height: number): FakeElement => {
            const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key });
            const baseSetAttribute = row.setAttribute.bind(row);

            row.setAttribute = (name: string, value: string): void => {
                if (name === "aria-posinset" || name === "aria-rowindex")
                    events.push(`write-index:${key}`);

                baseSetAttribute(name, value);
            };
            row.getBoundingClientRect = () => {
                events.push(`read-rect:${key}`);
                const currentTop = top - host.scrollTop;
                return { left: 0, top: currentTop, right: 400, bottom: currentTop + height, width: 400, height, x: 0, y: currentTop, toJSON: () => undefined };
            };

            return row;
        };

        const r0 = makeRow("k0", 0, 30);
        const r1 = makeRow("k1", 38, 30);
        host.append(r0, r1);
        host.rect = { left: 0, top: 0, width: 400, height: 200 };
        Object.assign(host, { scrollHeight: 3000 });

        const component = FakeElement.of("ui-items-view", { "data-ui-id": "21" }).append(host);
        fakeDocument.body.replaceChildren(component);

        let releaseRequest: (() => void) | null = null;
        const setRelease = (fn: () => void): void => {
            releaseRequest = fn;
        };
        const engine = new ItemsWindowEngine({
            root: real<ParentNode>(fakeDocument.body),
            requestWindow: () => new Promise<void>(resolve => {
                setRelease(resolve);
            })
        });

        engine.start();
        events.length = 0;

        // Scroll slightly so we are no longer at source top, capture shown row (`k0` at offset 0), then transition offset 0 -> 10 (inserting TopSpacer under 8px rowGap).
        host.scrollTop = 10;
        engine.noteShownRows();
        events.length = 0;

        host.setAttribute("data-ui-window-offset", "10");
        engine.sync([real<Element>(host)]);

        let lastRead = -1;

        for (let i = events.length - 1; i >= 0; i--) {
            if (events[i].startsWith("read-rect:")) {
                lastRead = i;
                break;
            }
        }

        const firstIndexWrite = events.findIndex(entry => entry.startsWith("write-index:"));

        assert.ok(lastRead >= 0 && firstIndexWrite > lastRead, `expected all rect reads before stampRowIndices writes, got: ${events.join(", ")}`);
        // TopSpacer transitioned absent -> 380px (`10 * 38` share pitch) plus 8px flex rowGap = +388px shift, so scrollTop moved from 10 to 398.
        assert.equal(Math.round(host.scrollTop), 398);

        // Trigger a counted requestOffsetAsync (which creates no PendingSpacer) and verify `finally` performs zero redundant rect reads or index writes.
        const pending = engine.requestOffsetAsync(real<Element>(host), 20);
        events.length = 0;
        const finish = releaseRequest as (() => void) | null;
        finish?.();
        await pending;

        assert.deepEqual(events, [], "counted window request without PendingSpacer skipped redundant finally noteShownRow + layout");
    }
    finally {
        computedRowGap = "0px";
    }
});

test("ItemsVirtualizationEngine measures each slot once and avoids double measureVirtualRows passes on remeasured", () => {
    let rectReads = 0;
    const items = Array.from({ length: 100 }, (_, index) => ({ key: `k${index}`, item: { Id: `k${index}` } }));
    const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
    const page = FakeElement.of("page").append(FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", { "data-ui-id": "31" }).append(host));

    host.rect = { left: 0, top: 0, width: 300, height: 200 };
    fakeDocument.body.replaceChildren(page);

    const engine = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
        root: page,
        metadata: { getItemValues: () => items, getItemsTemplateMetadata: () => undefined, getItemsFilterSortMetadata: () => undefined },
        templates: { getGroupTemplate: () => undefined, getEmptyTemplate: () => undefined },
        renderer: {
            getAncestorStack: () => [],
            renderItem: (_componentId: number, _item: unknown, key: string) => {
                const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(new FakeInput());
                // Non-default 48px height triggers `!state.prefixValid` remeasure pass on initial mount.
                row.getBoundingClientRect = () => {
                    rectReads++;
                    return { left: 0, top: 0, right: 300, bottom: 48, width: 300, height: 48, x: 0, y: 0, toJSON: () => undefined };
                };
                return row;
            }
        },
        state: {},
        dom: { invalidate: () => undefined }
    }));

    engine.sync(real<Element>(host));
    const mountedInitial = host.children.filter(child => child.hasAttribute("data-ui-key")).length;

    // Pass 1 mounted 13 rows (`ceil(200/32) + 6`) and measured each once (13 reads); Pass 2 (`remeasured = true`) narrowed to 11 rows (`ceil(200/48) + 6`) with 0 extra reads.
    assert.equal(mountedInitial, 11);
    assert.equal(rectReads, 13, "each initially mounted row was measured once without a double remeasure pass");

    // Small scroll within the same mounted range measures 0 boxes.
    rectReads = 0;
    host.scrollTop = 12;
    engine.sync(real<Element>(host));
    assert.equal(rectReads, 0, "scrolling without mounting new slots forced zero getBoundingClientRect calls");

    // Scroll down by 4 rows (192px, past k0..k12 into k13..): only the newly mounted rows are measured.
    rectReads = 0;
    host.scrollTop = 192;
    engine.sync(real<Element>(host));
    assert.ok(rectReads > 0 && rectReads <= 4, `expected only newly mounted rows (<= 4) to be measured, got ${rectReads}`);
});

test("CompiledBindingTemplate skips dead pre-Dynamic property hops while preserving Fixed-before-Dynamic failure semantics", () => {
    const reported: string[] = [];
    onNotCarried((_record, name) => reported.push(name));

    try {
        let ordersGetterTouched = 0;
        const item = { Title: "Alpha" };
        Object.defineProperty(item, "Orders", {
            get: () => {
                ordersGetterTouched++;
                return null;
            }
        });

        const resolved = evaluateCompiledBindingTemplate(
            [{ scopeComponentId: 12, item }],
            compileBindingTemplate("Orders.Items[].Title", [{ kind: "Dynamic", componentId: 12 }])
        );

        assert.equal(resolved.ok, true);
        if (resolved.ok)
            assert.equal(resolved.value, "Alpha");
        assert.equal(ordersGetterTouched, 0, "dead pre-Dynamic property segments were pruned at compile time");
        assert.deepEqual(reported, []);

        // Fixed lookup before Dynamic must STILL fail when the pre-Fixed path cannot be resolved.
        const fixedBeforeDynamic = evaluateCompiledBindingTemplate(
            [{ scopeComponentId: 12, item: { Title: "Alpha" } }],
            compileBindingTemplate("MissingMap[].Items[].Title", [{ kind: "Fixed", value: "bucket" }, { kind: "Dynamic", componentId: 12 }])
        );
        assert.equal(fixedBeforeDynamic.ok, false);
    }
    finally {
        onNotCarried(null);
    }
});

test("ItemsTemplateRenderer CompiledTemplatePlan resolves child-index paths before fillRow empties nested hosts and enforces the strict 8-op null skip allowlist", () => {
    const HostId = 100;
    const RowRootId = 101;
    const NestedListId = 102;
    const StaleNestedRowId = 103;
    const InputId = 104;

    // Build item template containing:
    // - safe null skips (Text empty, Attribute absent, Style absent, Class without family)
    // - unsafe null cases that MUST NOT be skipped:
    //   1. `convertsNull: true` (`placeholderText` writes `" "`)
    //   2. `fallbackValue` (`"Fallback"`)
    //   3. `classFamily` (`colorClass` clears server-painted `ui-color--primary`)
    //   4. `Property` op (`input.value` / `checked`)
    //   5. `Root`-scoped binding (`!isItemScoped`, clearing server-painted `"PaintedRoot"` when state holds `null`)
    //   6. Non-empty template prototype attribute (`RemoveAttribute` / pre-populated text)
    // - nested `[data-ui-items-host]` containing a stale row emptied by `fillRow`, followed by a sibling element whose child-index path must stay valid!
    const safeTitle = withAttributesList(FakeElement.of("safe-title", {}, "span"));
    const fallbackSpan = withAttributesList(FakeElement.of("fallback-span", {}, "span"));
    const familyBadge = withAttributesList(FakeElement.of("family-badge ui-color--primary", {}, "span"));
    const rootScopedSpan = withAttributesList(FakeElement.of("root-scoped", {}, "span"));
    rootScopedSpan.textContent = "PaintedRoot";

    const staleNestedRow = withAttributesList(FakeElement.of("stale-row", {
        "data-ui-id": String(StaleNestedRowId),
        "data-ui-bind-title": "9"
    }));
    const nestedHost = withAttributesList(FakeElement.of("nested-host", { "data-ui-items-host": "" })).append(staleNestedRow);
    const nestedList = withAttributesList(FakeElement.of("nested-list", { "data-ui-id": String(NestedListId) })).append(nestedHost);

    const inputEl = withAttributesList(new FakeInput());
    inputEl.value = "stale-value";
    const inputRoot = withAttributesList(FakeElement.of("ui-text-input", {
        "data-ui-id": String(InputId),
        "data-ui-bind-value": "6",
        "data-ui-bind-placeholder": "5"
    })).append(inputEl);

    const afterNestedSpan = withAttributesList(FakeElement.of("after-nested", { "data-ui-bind-after": "8" }, "span"));

    const rowTemplateRoot = withAttributesList(FakeElement.of("row-root", {
        "data-ui-id": String(RowRootId),
        "data-ui-bind-title": "1",
        "data-ui-bind-tooltip": "2",
        "data-ui-bind-fallback": "3",
        "data-ui-bind-color": "4",
        "data-ui-bind-root": "7"
    })).append(safeTitle, fallbackSpan, familyBadge, rootScopedSpan, nestedList, inputRoot, afterNestedSpan);

    const fragment = withAttributesList(fakeDocument.createDocumentFragment()).append(rowTemplateRoot);
    const cloneFragment = FakeElement.prototype.cloneNode;
    fragment.cloneNode = function (this: FakeElement, deep?: boolean): FakeElement {
        return withAttributesList(cloneFragment.call(this, deep));
    };

    const templateEl = withAttributesList(FakeElement.of("", { "data-ui-template": "default" }, "template"));
    Object.defineProperty(templateEl, "content", { value: fragment });
    const hostOwner = withAttributesList(FakeElement.of("ui-items-view", { "data-ui-id": String(HostId) })).append(templateEl);
    fakeDocument.body.replaceChildren(hostOwner);

    const metadata = new MetadataIndex(real<WebUIMetadata>({
        propertyDefinitions: [
            {
                propertyId: "Row.SafeTitle",
                componentTypeKey: "row",
                propertyName: "Title",
                operations: [
                    { kind: "Text", target: ".safe-title" },
                    { kind: "Style", name: "--custom-accent" },
                    { kind: "ToggleClass", name: "is-highlighted" },
                    { kind: "Data" }
                ]
            },
            {
                propertyId: "Row.SafeTooltip",
                componentTypeKey: "row",
                propertyName: "Tooltip",
                operations: [
                    { kind: "Attribute", name: "data-tooltip" },
                    { kind: "ToggleAttribute", name: "data-has-tooltip" }
                ]
            },
            {
                propertyId: "Row.FallbackText",
                componentTypeKey: "row",
                propertyName: "Fallback",
                operations: [{ kind: "Text", target: ".fallback-span" }]
            },
            {
                propertyId: "Row.Color",
                componentTypeKey: "row",
                propertyName: "Color",
                operations: [{ kind: "Class", target: ".family-badge", converter: "colorClass" }]
            },
            {
                propertyId: "Input.Placeholder",
                componentTypeKey: "input",
                propertyName: "Placeholder",
                operations: [{ kind: "Attribute", target: "input", name: "placeholder", converter: "placeholderText", convertsNull: true }]
            },
            {
                propertyId: "Input.Value",
                componentTypeKey: "input",
                propertyName: "Value",
                operations: [{ kind: "Property", target: "input", name: "value" }]
            },
            {
                propertyId: "Row.RootNote",
                componentTypeKey: "row",
                propertyName: "Root",
                operations: [{ kind: "Text", target: ".root-scoped" }]
            },
            {
                propertyId: "Row.After",
                componentTypeKey: "row",
                propertyName: "After",
                operations: [{ kind: "Text" }]
            },
            {
                propertyId: "Stale.Title",
                componentTypeKey: "stale",
                propertyName: "Title",
                operations: [{ kind: "Text" }]
            }
        ],
        bindings: [
            { bindingId: 1, componentId: RowRootId, propertyId: "Row.SafeTitle", itemTemplate: "Items[].Title", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] },
            { bindingId: 2, componentId: RowRootId, propertyId: "Row.SafeTooltip", itemTemplate: "Items[].Tooltip", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] },
            { bindingId: 3, componentId: RowRootId, propertyId: "Row.FallbackText", itemTemplate: "Items[].Fallback", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }], fallbackValue: "DefaultWords" },
            { bindingId: 4, componentId: RowRootId, propertyId: "Row.Color", itemTemplate: "Items[].Color", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] },
            { bindingId: 5, componentId: InputId, propertyId: "Input.Placeholder", itemTemplate: "Items[].Placeholder", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] },
            { bindingId: 6, componentId: InputId, propertyId: "Input.Value", itemTemplate: "Items[].InputValue", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] },
            { bindingId: 7, componentId: RowRootId, propertyId: "Row.RootNote" },
            { bindingId: 8, componentId: RowRootId, propertyId: "Row.After", itemTemplate: "Items[].After", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] },
            // Non-optional binding on stale nested row targeting missing scope 999: must NOT warn or run after `fillRow` empties `nestedHost`.
            { bindingId: 9, componentId: StaleNestedRowId, propertyId: "Stale.Title", itemTemplate: "Nested[].Title", itemTemplateParameters: [{ kind: "Dynamic", componentId: 999 }] }
        ],
        events: [],
        items: [{ componentId: HostId, fallbackTemplateKey: "default" }],
        itemsFilterSort: [],
        validations: []
    }));

    const state = new PropertyStateStore();
    const rootBinding = metadata.getBindingById(7)!;
    state.set(rootBinding, [], null);

    const realOps = new DomOperationRegistry();
    const appliedProperties: string[] = [];
    const trackedOps = {
        apply: (ctx: Parameters<typeof realOps.apply>[0]): void => {
            appliedProperties.push(ctx.resolved.propertyId);
            realOps.apply(ctx);
        }
    };

    const dom = new DomRegistry(real<ParentNode>(fakeDocument.body));
    const templates = new ItemsTemplateRegistry(dom);
    const renderer = new ItemsTemplateRenderer(
        metadata,
        templates,
        real({ converters: new ConverterRegistry(), rowDecorators: new Map() }),
        trackedOps,
        state
    );

    // Emulate `HeldSurfaceStore.fillHeldCollections`: empty `[data-ui-items-host]` inside the cloned row via `replaceChildren()`.
    renderer.setRowFiller(row => {
        for (const host of (row as unknown as FakeElement).querySelectorAll("[data-ui-items-host]"))
            host.replaceChildren();
    });

    // Render row 1 with all item properties omitted (`null` on the wire) except `After`.
    const row1 = renderer.renderItem(HostId, { id: "r1", After: "StillResolved" }, "r1") as unknown as FakeElement;
    assert.ok(row1 !== null);

    // Safe 8-op null bindings (`Row.SafeTitle` and `Row.SafeTooltip`) and detached `Stale.Title` were completely skipped!
    assert.equal(appliedProperties.includes("Row.SafeTitle"), false, "Safe Text/Style/ToggleClass/Data null operations should be skipped on clone");
    assert.equal(appliedProperties.includes("Row.SafeTooltip"), false, "Safe Attribute/ToggleAttribute null operations should be skipped on clone");
    assert.equal(appliedProperties.includes("Stale.Title"), false, "Detached stale nested row emptied by fillRow should be skipped");

    // Non-skippable null cases MUST all have executed properly:
    assert.equal(row1.querySelector(".fallback-span")?.textContent, "DefaultWords", "fallbackValue was applied on null item property");
    assert.equal(row1.querySelector(".family-badge")?.classList.contains("ui-color--primary"), false, "classFamily cleared server-painted class on null");
    assert.equal(row1.querySelector("input")?.getAttribute("placeholder"), " ", "convertsNull converter ran on null");
    assert.equal((row1.querySelector("input") as FakeInput | null)?.value, "", "Property op cleared input.value on null");
    assert.equal(row1.querySelector(".root-scoped")?.textContent, "", "Root-scoped null state cleared server-painted text");
    assert.equal(row1.querySelector(".after-nested")?.textContent, "StillResolved", "Sibling after mutated nested host resolved cleanly from cached plan");

    // Render row 2 with non-null `Title` and `Tooltip` to prove cached `CompiledTemplatePlan` applies values on subsequent clones without re-walking `createTreeWalker`.
    let treeWalkerCalls = 0;
    Object.assign(fakeDocument, {
        createTreeWalker: (root: FakeElement) => {
            treeWalkerCalls++;
            return createTreeWalker(root);
        }
    });

    const row2 = renderer.renderItem(HostId, { id: "r2", Title: "Row Two", Tooltip: "Tip", After: "Second" }, "r2") as unknown as FakeElement;
    assert.ok(row2 !== null);
    assert.equal(treeWalkerCalls, 0, "second clone reused cached WeakMap CompiledTemplatePlan with zero TreeWalker runs");
    assert.equal(row2.querySelector(".safe-title")?.textContent, "Row Two");
    assert.equal(row2.getAttribute("data-tooltip"), "Tip");
    assert.equal(row2.hasAttribute("data-has-tooltip"), true);
});

test("ItemsVirtualizationEngine partial updateValue on mounted rows never jumps scroll when height is unchanged, re-measures when height changes, and invalidates retired keptAsDrawn focused rows", () => {
    const heightsByKey = new Map<string, number>();
    const items = Array.from({ length: 100 }, (_, index) => {
        const key = `k${index}`;
        heightsByKey.set(key, 60);
        return { key, item: { Id: key, Status: "Idle", Text: `Row ${index}` } };
    });

    const host = FakeElement.of("ui-items-view__host", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
    const page = FakeElement.of("page").append(FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", { "data-ui-id": "41" }).append(host));
    host.rect = { left: 0, top: 0, width: 320, height: 240 };
    fakeDocument.body.replaceChildren(page);

    const engine = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
        root: page,
        metadata: { getItemValues: () => items, getItemsTemplateMetadata: () => undefined, getItemsFilterSortMetadata: () => undefined },
        templates: { getGroupTemplate: () => undefined, getEmptyTemplate: () => undefined },
        renderer: {
            getAncestorStack: () => [],
            renderItem: (_componentId: number, item: unknown, key: string) => {
                const input = new FakeInput();
                input.value = String((item as { Text?: string }).Text ?? "");
                const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(input);
                row.getBoundingClientRect = () => {
                    const height = heightsByKey.get(key) ?? 60;
                    return { left: 0, top: 0, right: 320, bottom: height, width: 320, height, x: 0, y: 0, toJSON: () => undefined };
                };
                return row;
            }
        },
        state: {},
        dom: { invalidate: () => undefined }
    }));

    engine.sync(real<Element>(host));

    // Scroll down to 3000px (`k50` at 60px/row) and settle measurements there.
    host.scrollTop = 3000;
    engine.sync(real<Element>(host));
    assert.equal(host.scrollTop, 3000);

    // 1. Patch `Status` on every currently mounted row WITHOUT changing any row height, then scroll by 1px:
    //    must NOT drop measured 60px heights back to DefaultItemSize (32px) or jump scrollTop backward!
    const mountedRows = host.children.filter(child => child.hasAttribute("data-ui-key"));
    assert.ok(mountedRows.length > 0);
    for (const mounted of mountedRows) {
        const key = mounted.getAttribute("data-ui-key")!;
        assert.equal(engine.updateValue(real<Element>(host), key, [{ kind: "property", name: "Status" }], "Online"), true);
    }

    host.scrollTop = 3001;
    engine.sync(real<Element>(host));
    assert.equal(Math.round(host.scrollTop), 3001, "non-resizing partial updateValue held scrollTop steady without DefaultItemSize jump");

    // 2. Patch `Text` on mounted row `k50` so its rendered height doubles from 60px to 120px, then sync:
    //    measureVirtualRows must re-measure the dirty mounted row (+60px on k50, plus updated running-mean estimate on unmeasured slots).
    let k50RectReads = 0;
    const k50Element = host.children.find(child => child.getAttribute("data-ui-key") === "k50")!;
    const baseK50Rect = k50Element.getBoundingClientRect.bind(k50Element);
    k50Element.getBoundingClientRect = () => {
        k50RectReads++;
        return baseK50Rect();
    };
    const extentBefore = host.children
        .filter(child => child.hasAttribute("data-ui-window-spacer"))
        .reduce((sum, spacer) => sum + (Number.parseFloat(String(spacer.style.height ?? "")) || 0), 0)
        + host.children.filter(child => child.hasAttribute("data-ui-key")).length * 60;

    heightsByKey.set("k50", 120);
    assert.equal(engine.updateValue(real<Element>(host), "k50", [{ kind: "property", name: "Text" }], "Wrapped onto two lines"), true);
    engine.sync(real<Element>(host));

    const mountedHeightSumAfter = host.children
        .filter(child => child.hasAttribute("data-ui-key"))
        .reduce((sum, child) => sum + (heightsByKey.get(child.getAttribute("data-ui-key")!) ?? 60), 0);
    const spacerTotalAfter = host.children
        .filter(child => child.hasAttribute("data-ui-window-spacer"))
        .reduce((sum, spacer) => sum + (Number.parseFloat(String(spacer.style.height ?? "")) || 0), 0);
    assert.equal(k50RectReads, 1, "dirty mounted row k50 was re-measured once in measureVirtualRows");
    assert.ok(
        (spacerTotalAfter + mountedHeightSumAfter) >= extentBefore + 60,
        "partial updateValue that changed row height re-measured dirty slot and grew virtualized extent"
    );

    // 3. Focus an input inside `k51`, replace `k51`'s whole item (`path = []`) with a 108px item while focused (`keptAsDrawn`),
    //    then move focus away and sync: retiring `keptAsDrawn` must invalidate `k51`'s height and measure 108px immediately!
    const k51Row = host.children.find(child => child.getAttribute("data-ui-key") === "k51")!;
    const k51Input = k51Row.querySelector("input")!;
    fakeDocument.activeElement = k51Input;

    heightsByKey.set("k51", 108);
    assert.equal(engine.updateValue(real<Element>(host), "k51", [], { Id: "k51", Status: "Replaced", Text: "Tall replacement" }), true);

    fakeDocument.activeElement = null;
    let k51MeasuredAfterBlur = 0;
    engine.sync(real<Element>(host));

    const replacedK51 = host.children.find(child => child.getAttribute("data-ui-key") === "k51")!;
    assert.notEqual(replacedK51, k51Row, "focused row was re-rendered after focus left");
    const origRect = replacedK51.getBoundingClientRect.bind(replacedK51);
    replacedK51.getBoundingClientRect = () => {
        k51MeasuredAfterBlur++;
        return origRect();
    };
    // Subsequent scroll pass should NOT re-measure `replacedK51` because its 108px height was already measured synchronously on retirement!
    host.scrollTop = 3005;
    engine.sync(real<Element>(host));
    assert.equal(k51MeasuredAfterBlur, 0, "retired keptAsDrawn replacement row was already measured at 108px on mount");

    engine.dispose();
});

test("CompiledTemplatePlan prevents multi-binding same-channel null-skip collisions, skips detached operation targets inside emptied nested hosts, and checks undefined conversions", () => {
    const HostId = 200;
    const RowRootId = 201;
    const NestedCompId = 202;

    const sharedTitle = withAttributesList(FakeElement.of("shared-title", {}, "span"));
    const undefinedSpan = withAttributesList(FakeElement.of("undefined-span", {}, "span"));
    const detachedInsideHost = withAttributesList(FakeElement.of("detached-target", {}, "span"));
    const nestedHost = withAttributesList(FakeElement.of("nested-host", { "data-ui-items-host": "" })).append(detachedInsideHost);
    const nestedComp = withAttributesList(FakeElement.of("nested-comp", {
        "data-ui-id": String(NestedCompId),
        "data-ui-bind-outer": "4"
    })).append(nestedHost);

    const rowTemplateRoot = withAttributesList(FakeElement.of("row-root", {
        "data-ui-id": String(RowRootId),
        "data-ui-bind-first": "1",
        "data-ui-bind-second": "2",
        "data-ui-bind-undef": "3"
    })).append(sharedTitle, undefinedSpan, nestedComp);

    const fragment = withAttributesList(fakeDocument.createDocumentFragment()).append(rowTemplateRoot);
    const cloneFragment = FakeElement.prototype.cloneNode;
    fragment.cloneNode = function (this: FakeElement, deep?: boolean): FakeElement {
        return withAttributesList(cloneFragment.call(this, deep));
    };

    const templateEl = withAttributesList(FakeElement.of("", { "data-ui-template": "default" }, "template"));
    Object.defineProperty(templateEl, "content", { value: fragment });
    const hostOwner = withAttributesList(FakeElement.of("ui-items-view", { "data-ui-id": String(HostId) })).append(templateEl);
    fakeDocument.body.replaceChildren(hostOwner);

    const metadata = new MetadataIndex(real<WebUIMetadata>({
        propertyDefinitions: [
            { propertyId: "Row.FirstText", componentTypeKey: "row", propertyName: "First", operations: [{ kind: "Text", target: ".shared-title" }] },
            { propertyId: "Row.SecondText", componentTypeKey: "row", propertyName: "Second", operations: [{ kind: "Text", target: ".shared-title" }] },
            { propertyId: "Row.UndefText", componentTypeKey: "row", propertyName: "Undef", operations: [{ kind: "Text", target: ".undefined-span", converter: "undefAware" }] },
            { propertyId: "Nested.OuterProp", componentTypeKey: "nested", propertyName: "Outer", operations: [{ kind: "Text", target: ".detached-target" }] }
        ],
        bindings: [
            { bindingId: 1, componentId: RowRootId, propertyId: "Row.FirstText", itemTemplate: "Items[].First", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] },
            { bindingId: 2, componentId: RowRootId, propertyId: "Row.SecondText", itemTemplate: "Items[].Second", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] },
            { bindingId: 3, componentId: RowRootId, propertyId: "Row.UndefText", itemTemplate: "Items[].Undef", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] },
            { bindingId: 4, componentId: NestedCompId, propertyId: "Nested.OuterProp", itemTemplate: "Items[].Outer", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowRootId }] }
        ],
        events: [],
        items: [{ componentId: HostId, fallbackTemplateKey: "default" }],
        itemsFilterSort: [],
        validations: []
    }));

    const converters = new ConverterRegistry();
    converters.register({
        name: "undefAware",
        convert: ({ value }) => value === undefined ? "FromUndefined" : value === null ? null : String(value)
    });

    const realOps = new DomOperationRegistry();
    const appliedTargets: FakeElement[] = [];
    const trackedOps = {
        apply: (ctx: Parameters<typeof realOps.apply>[0]): void => {
            appliedTargets.push(ctx.target as unknown as FakeElement);
            realOps.apply(ctx);
        }
    };

    const dom = new DomRegistry(real<ParentNode>(fakeDocument.body));
    const templates = new ItemsTemplateRegistry(dom);
    const renderer = new ItemsTemplateRenderer(
        metadata,
        templates,
        real({ converters, rowDecorators: new Map() }),
        trackedOps,
        new PropertyStateStore()
    );

    renderer.setRowFiller(row => {
        for (const host of (row as unknown as FakeElement).querySelectorAll("[data-ui-items-host]"))
            host.replaceChildren();
    });

    const itemWithExplicitUndefined: Record<string, unknown> = { id: "r1", First: "WrittenFirst", Outer: "ShouldSkipDetachedTarget", Undef: undefined };
    const rendered = renderer.renderItem(HostId, itemWithExplicitUndefined, "r1") as unknown as FakeElement;
    assert.ok(rendered !== null);

    // 1. Binding 2 (`Second` omitted -> `null`) collided on `.shared-title:text` with Binding 1 (`First`), so it ran and cleared `.shared-title`!
    assert.equal(rendered.querySelector(".shared-title")?.textContent, "", "second binding targeting same text channel was not skipped on null");

    // 2. Custom converter returning non-empty text for `undefined` (while returning `null` for `null`) ran properly!
    assert.equal(rendered.querySelector(".undefined-span")?.textContent, "FromUndefined", "undefined value invoked converter returning non-empty text for undefined");

    // 3. Operation target inside `[data-ui-items-host]` detached by `fillRow` was NOT written to after detachment!
    assert.equal(
        appliedTargets.some(target => !rendered.contains(target)),
        false,
        "detached operation target inside emptied nested items-host was skipped"
    );
});

test("TreeEngine and collectComponents discover and lay out a nested .ui-tree dynamically mounted inside an outer .ui-tree row container", () => {
    const outerRowContent = FakeElement.of("custom-slot");
    const outerRow = FakeElement.of(TreeRowClass, { "data-ui-key": "outer-1" })
        .append(FakeElement.of(TreeNodeClass).append(FakeElement.of(TreeNodeTextClass), outerRowContent));
    const outerHost = FakeElement.of("ui-tree__host", { "data-ui-items-host": "" }).append(outerRow);
    const outerTree = FakeElement.of(TreeRootClass, { "data-ui-id": "51" }).append(outerHost);

    fakeDocument.body.replaceChildren(outerTree);
    const engine = new TreeEngine({ root: real<ParentNode>(fakeDocument.body) });

    // Dynamically mount an inner `.ui-tree` inside `outerRowContent` (a container inside `outerTree`, neither `.ui-tree__row` nor `[data-ui-items-host]`).
    const innerFolder = FakeElement.of(TreeRowClass, { "data-ui-key": "inner-root" })
        .append(FakeElement.of(TreeNodeClass, { "data-ui-tree-expanded": "" }).append(FakeElement.of(TreeNodeTextClass)));
    const innerChild = FakeElement.of(TreeRowClass, { "data-ui-key": "inner-child" })
        .append(FakeElement.of(TreeNodeClass, { "data-ui-tree-parent": "inner-root" }).append(FakeElement.of(TreeNodeTextClass)));
    const innerHost = FakeElement.of("ui-tree__host", { "data-ui-items-host": "" }).append(innerFolder, innerChild);
    const innerTree = FakeElement.of(TreeRootClass, { "data-ui-id": "52" }).append(innerHost);
    const wrapper = FakeElement.of("nested-wrapper").append(innerTree);
    outerRowContent.append(wrapper);

    const record = real<MutationRecord>({
        type: "childList",
        target: outerRowContent,
        addedNodes: [wrapper],
        removedNodes: []
    });

    for (const notify of [...mutationObservers])
        notify([record]);

    assert.equal(innerFolder.getAttribute("aria-level"), "1", "nested tree root row received aria-level=1");
    assert.equal(innerFolder.getAttribute("aria-expanded"), "true", "nested tree folder received aria-expanded=true");
    assert.equal(innerChild.getAttribute("aria-level"), "2", "nested tree child row received aria-level=2");
    assert.equal((innerChild.style.getPropertyValue as (name: string) => string)("--ui-tree-depth"), "1", "nested tree child row received --ui-tree-depth=1");

    // Variant swap inside `.ui-tree__node` (`TreeNodeWrapperClass`) must also trigger `TreeEngine` row layout (`movesRows`).
    const wrappedSlot = FakeElement.of(TreeNodeWrapperClass).append(FakeElement.of(TreeNodeClass).append(FakeElement.of(TreeNodeTextClass)));
    const variantRow = FakeElement.of(TreeRowClass, { "data-ui-key": "outer-variant" }).append(wrappedSlot);
    outerHost.append(variantRow);
    for (const notify of [...mutationObservers])
        notify([real<MutationRecord>({ type: "childList", target: outerHost, addedNodes: [variantRow], removedNodes: [] })]);
    assert.equal(variantRow.getAttribute("aria-level"), "1");

    const swappedChildNode = FakeElement.of(TreeNodeClass, { "data-ui-tree-parent": "outer-1" }).append(FakeElement.of(TreeNodeTextClass));
    wrappedSlot.replaceChildren(swappedChildNode);
    for (const notify of [...mutationObservers])
        notify([real<MutationRecord>({ type: "childList", target: wrappedSlot, addedNodes: [swappedChildNode], removedNodes: [] })]);

    assert.equal(variantRow.getAttribute("aria-level"), "2", "variant swap inside .ui-tree__node updated aria-level to 2");

    engine.dispose();
});

test("ItemsWindowEngine upward Before transition (offset > 0 -> 0) holds visual anchor across TopSpacer removal with rowGap and respects keepHeldRow", () => {
    computedRowGap = "8px";

    try {
        const host = FakeElement.of("ui-items-view__host", {
            "data-ui-items-host": "",
            "data-ui-host-mode": "windowed",
            "data-ui-window-size": "4",
            "data-ui-window-offset": "2",
            "data-ui-window-total": "20",
            "data-ui-window-more-before": "true",
            "data-ui-window-more-after": "true"
        });
        host.rect = { left: 0, top: 0, width: 400, height: 160 };
        Object.assign(host, { scrollHeight: 800 });

        const rowHeights = new Map<string, number>([["k0", 52], ["k1", 44], ["k2", 36], ["k3", 36]]);
        const layoutTopOf = (row: FakeElement): number => {
            let y = 0;
            const gap = 8;
            let count = 0;

            for (const child of host.children) {
                if (child === row)
                    return y - host.scrollTop;

                const h = child.hasAttribute("data-ui-window-spacer")
                    ? (Number.parseFloat(String(child.style.height ?? "")) || 0)
                    : (rowHeights.get(child.getAttribute("data-ui-key") ?? "") ?? 36);
                y += h + gap;
                count++;
            }

            return count > 0 ? y - host.scrollTop : 0;
        };

        const makeDynamicRow = (key: string): FakeElement => {
            const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key });
            row.getBoundingClientRect = () => {
                const top = layoutTopOf(row);
                const height = rowHeights.get(key) ?? 36;
                return { left: 0, top, right: 400, bottom: top + height, width: 400, height, x: 0, y: top, toJSON: () => undefined };
            };
            return row;
        };

        const k2 = makeDynamicRow("k2");
        const k3 = makeDynamicRow("k3");
        host.append(k2, k3);

        const component = FakeElement.of("ui-items-view", { "data-ui-id": "61" }).append(host);
        fakeDocument.body.replaceChildren(component);

        const engine = new ItemsWindowEngine({
            root: real<ParentNode>(fakeDocument.body),
            requestWindow: () => Promise.resolve()
        });

        engine.start();

        // Position viewport so `k2` sits at visual offset +14px from viewport top, capture shown anchor, then prepend taller variable-height rows `k0` (52px) and `k1` (44px) and drop offset 2 -> 0 (removing TopSpacer)!
        host.scrollTop = layoutTopOf(k2) + host.scrollTop - 14;
        const visualBefore = k2.getBoundingClientRect().top;
        assert.equal(Math.round(visualBefore), 14);

        engine.noteShownRows();

        const k0 = makeDynamicRow("k0");
        const k1 = makeDynamicRow("k1");
        // Insert k0 and k1 at the front of `host` (even before TopSpacer, exercising `seatSpacers` + `TopSpacer` removal + `gapDelta`)!
        host.insertBefore(k0, host.firstElementChild);
        host.insertBefore(k1, k0.nextElementSibling);
        host.setAttribute("data-ui-window-offset", "0");
        host.removeAttribute("data-ui-window-more-before");

        engine.sync([real<Element>(host)]);

        const visualAfter = k2.getBoundingClientRect().top;
        assert.ok(Math.abs(visualAfter - visualBefore) < 1, `expected k2 visual position to stay at ${visualBefore}px within <1px across upward TopSpacer removal, got ${visualAfter}px`);

        // Verify `revealItem` + `keepHeldRow` during `sync` clears stale scroll assumptions cleanly.
        assert.equal(revealItem(real<Element>(host), "k3", "Start", "auto"), true);
        engine.sync([real<Element>(host)]);
        assert.ok(Math.abs(k3.getBoundingClientRect().top) < 1, "keepHeldRow held revealed row k3 at viewport Start");
        letGoOfRow(real<Element>(host));

        engine.dispose();
    }
    finally {
        computedRowGap = "0px";
    }
});

test("CompiledTemplatePlan dynamically resolves unmatched and state-dependent selector targets (TooltipNamedTitleOperations, ReachableBadgeTarget, and mutated class selectors) with safe channel/null-skip handling", () => {
    const HostId = 300;
    const RowId = 301;
    const UntitledProtoBtnId = 302;
    const TitledProtoBtnId = 303;
    const CaptionId = 304;
    const ClassTargetCompId = 305;

    const TooltipNamedUntitledTarget = ":scope[data-ui-tooltip-named]:not([data-ui-text-title]), :scope:not([data-ui-text-title]) > [data-ui-tooltip-named]";
    const TooltipNamedTitledTarget = ":scope[data-ui-tooltip-named][data-ui-text-title], :scope[data-ui-text-title] > [data-ui-tooltip-named]";
    const ReachableBadgeTarget = ".ui-text__badge[data-ui-tooltip-press]:not([data-ui-help-badge])";

    // 1. Untitled prototype button (`data-ui-tooltip-named`, initially NO `data-ui-text-title` -> `TooltipNamedTitledTarget` unmatched on prototype!).
    // Also includes a later static `aria-label` override binding (`bindingId: 10`) to prove dynamic `comp:root:attr:aria-label` channel collision prevents skipping initial `null`!
    const untitledBtnText = withAttributesList(FakeElement.of("ui-text__title", { "data-ui-bind-title": "2" }, "span"));
    const untitledProtoBtn = withAttributesList(FakeElement.of("ui-button", {
        "data-ui-id": String(UntitledProtoBtnId),
        "data-ui-tooltip-named": "",
        "data-ui-bind-tooltip": "1",
        "data-ui-bind-override": "10",
        "data-ui-bind-unrelated": "11"
    }, "button")).append(untitledBtnText);

    // 2. Titled prototype button (`data-ui-tooltip-named` + `data-ui-text-title` on prototype -> `TooltipNamedUntitledTarget` unmatched on prototype!).
    // Note `Title` binding is on the button root BEFORE `Tooltip` binding on child/after, testing both transition directions.
    const titledBtnText = withAttributesList(FakeElement.of("ui-text__title", { "data-ui-bind-title": "4" }, "span"));
    titledBtnText.textContent = "ProtoTitle";
    const titledProtoBtn = withAttributesList(FakeElement.of("ui-button", {
        "data-ui-id": String(TitledProtoBtnId),
        "data-ui-tooltip-named": "",
        "data-ui-text-title": "",
        "data-ui-bind-tooltip": "3"
    }, "button")).append(titledBtnText);

    // 3. Caption with `.ui-text__badge` where an earlier binding toggles `data-ui-tooltip-press` and `data-ui-help-badge`,
    // followed by `CaptionBadgeTooltipOperations` targeting `ReachableBadgeTarget`.
    const badgeEl = withAttributesList(FakeElement.of("ui-text__badge", {
        "data-ui-bind-pressable": "5",
        "data-ui-bind-help": "6",
        "data-ui-bind-tooltip": "7"
    }, "span"));
    const captionComp = withAttributesList(FakeElement.of("ui-input-caption", {
        "data-ui-id": String(CaptionId)
    })).append(badgeEl);

    // 4. Component where Binding 8 toggles `.is-target` across two slots (prototype starts with `.is-target` on slotA) and Binding 9 writes Text to `.is-target`.
    const slotA = withAttributesList(FakeElement.of("slot-a is-target", {}, "span"));
    slotA.textContent = "PaintedA";
    const slotB = withAttributesList(FakeElement.of("slot-b", {}, "span"));
    const classTargetComp = withAttributesList(FakeElement.of("class-comp", {
        "data-ui-id": String(ClassTargetCompId),
        "data-ui-bind-pick-a": "8",
        "data-ui-bind-pick-b": "12",
        "data-ui-bind-active-text": "9"
    })).append(slotA, slotB);

    const rowTemplateRoot = withAttributesList(FakeElement.of("row-root", {
        "data-ui-id": String(RowId)
    })).append(untitledProtoBtn, titledProtoBtn, captionComp, classTargetComp);

    const fragment = withAttributesList(fakeDocument.createDocumentFragment()).append(rowTemplateRoot);
    const cloneFragment = FakeElement.prototype.cloneNode;
    fragment.cloneNode = function (this: FakeElement, deep?: boolean): FakeElement {
        return withAttributesList(cloneFragment.call(this, deep));
    };

    const templateEl = withAttributesList(FakeElement.of("", { "data-ui-template": "default" }, "template"));
    Object.defineProperty(templateEl, "content", { value: fragment });
    const hostOwner = withAttributesList(FakeElement.of("ui-items-view", { "data-ui-id": String(HostId) })).append(templateEl);
    fakeDocument.body.replaceChildren(hostOwner);

    const metadata = new MetadataIndex(real<WebUIMetadata>({
        propertyDefinitions: [
            {
                propertyId: "Button.Tooltip",
                componentTypeKey: "button",
                propertyName: "Tooltip",
                operations: [
                    { kind: "Attribute", name: "data-ui-tooltip", converter: "nonBlankText" },
                    { kind: "Attribute", name: "aria-label", target: TooltipNamedUntitledTarget, converter: "inlineMarkupPlainText", optional: true }
                ]
            },
            {
                propertyId: "Button.Title",
                componentTypeKey: "button",
                propertyName: "Title",
                operations: [
                    { kind: "Text" },
                    { kind: "ToggleAttribute", name: "data-ui-text-title", target: "root", condition: "HasText" },
                    { kind: "RemoveAttribute", name: "aria-label", target: TooltipNamedTitledTarget, optional: true },
                    { kind: "tooltip-name", name: "aria-label", target: TooltipNamedUntitledTarget, optional: true }
                ]
            },
            {
                propertyId: "Button.AriaOverride",
                componentTypeKey: "button",
                propertyName: "Override",
                operations: [{ kind: "Attribute", name: "aria-label" }]
            },
            {
                propertyId: "Button.UnrelatedSafeAttr",
                componentTypeKey: "button",
                propertyName: "Unrelated",
                operations: [{ kind: "Attribute", name: "data-extra" }]
            },
            {
                propertyId: "Badge.Pressable",
                componentTypeKey: "caption",
                propertyName: "Pressable",
                operations: [{ kind: "ToggleAttribute", name: "data-ui-tooltip-press", condition: "IsTrue" }]
            },
            {
                propertyId: "Badge.IsHelp",
                componentTypeKey: "caption",
                propertyName: "Help",
                operations: [{ kind: "ToggleAttribute", name: "data-ui-help-badge", condition: "IsTrue" }]
            },
            {
                propertyId: "Badge.Tooltip",
                componentTypeKey: "caption",
                propertyName: "Tooltip",
                operations: [
                    { kind: "Attribute", name: "data-ui-tooltip", converter: "nonBlankText" },
                    { kind: "ToggleAttribute", name: "tabindex", target: ReachableBadgeTarget, condition: "HasText", value: "0", optional: true },
                    { kind: "ToggleAttribute", name: "role", target: ReachableBadgeTarget, condition: "HasText", value: "button", optional: true },
                    { kind: "Attribute", name: "aria-label", target: ReachableBadgeTarget, converter: "inlineMarkupPlainText", optional: true },
                    { kind: "Text", target: ".ui-text__help", converter: "inlineMarkupPlainText", optional: true }
                ]
            },
            {
                propertyId: "ClassComp.PickA",
                componentTypeKey: "class-comp",
                propertyName: "PickA",
                operations: [{ kind: "ToggleClass", name: "is-target", target: ".slot-a", condition: "IsTrue" }]
            },
            {
                propertyId: "ClassComp.PickB",
                componentTypeKey: "class-comp",
                propertyName: "PickB",
                operations: [{ kind: "ToggleClass", name: "is-target", target: ".slot-b", condition: "IsTrue" }]
            },
            {
                propertyId: "ClassComp.ActiveText",
                componentTypeKey: "class-comp",
                propertyName: "ActiveText",
                operations: [{ kind: "Text", target: ".is-target" }]
            }
        ],
        bindings: [
            { bindingId: 1, componentId: UntitledProtoBtnId, propertyId: "Button.Tooltip", itemTemplate: "Items[].UntitledTip", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 10, componentId: UntitledProtoBtnId, propertyId: "Button.AriaOverride", itemTemplate: "Items[].OverrideAria", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 11, componentId: UntitledProtoBtnId, propertyId: "Button.UnrelatedSafeAttr", itemTemplate: "Items[].Unrelated", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 2, componentId: UntitledProtoBtnId, propertyId: "Button.Title", itemTemplate: "Items[].UntitledTitle", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 3, componentId: TitledProtoBtnId, propertyId: "Button.Tooltip", itemTemplate: "Items[].TitledTip", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 4, componentId: TitledProtoBtnId, propertyId: "Button.Title", itemTemplate: "Items[].TitledTitle", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 5, componentId: CaptionId, propertyId: "Badge.Pressable", itemTemplate: "Items[].Pressable", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 6, componentId: CaptionId, propertyId: "Badge.IsHelp", itemTemplate: "Items[].IsHelp", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 7, componentId: CaptionId, propertyId: "Badge.Tooltip", itemTemplate: "Items[].BadgeTip", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 8, componentId: ClassTargetCompId, propertyId: "ClassComp.PickA", itemTemplate: "Items[].PickA", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 12, componentId: ClassTargetCompId, propertyId: "ClassComp.PickB", itemTemplate: "Items[].PickB", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 9, componentId: ClassTargetCompId, propertyId: "ClassComp.ActiveText", itemTemplate: "Items[].ActiveText", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] }
        ],
        events: [],
        items: [{ componentId: HostId, fallbackTemplateKey: "default" }],
        itemsFilterSort: [],
        validations: []
    }));

    const realOps = new DomOperationRegistry();
    const appliedProperties: string[] = [];
    const trackedOps = {
        apply: (ctx: Parameters<typeof realOps.apply>[0]): void => {
            appliedProperties.push(ctx.resolved.propertyId);
            realOps.apply(ctx);
        }
    };

    const dom = new DomRegistry(real<ParentNode>(fakeDocument.body));
    const templates = new ItemsTemplateRegistry(dom);
    const renderer = new ItemsTemplateRenderer(
        metadata,
        templates,
        real({ converters: new ConverterRegistry(), rowDecorators: new Map() }),
        trackedOps,
        new PropertyStateStore()
    );

    // Row 1:
    // - `untitledProtoBtn`: receives BOTH `UntitledTip = "**Delete** row"` and `UntitledTitle = "Delete"` (and `OverrideAria = undefined`).
    //   `Tooltip` writes `aria-label="Delete row"`, `OverrideAria` (`null`) is NOT skipped (collided with dynamic `comp:root:attr:aria-label`),
    //   `Unrelated` (`null`) IS skipped (`data-extra` never collided!), and `Title` sets `data-ui-text-title` and dynamically resolves
    //   `TooltipNamedTitledTarget` to REMOVE `aria-label` while NOT running `TooltipNamedUntitledTarget`!
    // - `titledProtoBtn`: starts WITH `data-ui-text-title` on prototype, receives `TitledTip = "Inspect **item**"` and `TitledTitle = ""`!
    //   `Title` clears `data-ui-text-title` and dynamically resolves `TooltipNamedUntitledTarget` (which was unmatched on prototype!) to write `aria-label="Inspect item"`!
    // - `captionComp`: `Pressable = true`, `IsHelp = false`, `BadgeTip = "More **details**"` -> `ReachableBadgeTarget` dynamically matches `.ui-text__badge`!
    // - `classTargetComp`: `PickA = false`, `PickB = true`, `ActiveText = "MovedToB"` -> `.is-target` dynamically moves from `slotA` to `slotB`!
    const row1 = renderer.renderItem(HostId, {
        id: "r1",
        UntitledTip: "**Delete** row",
        UntitledTitle: "Delete",
        TitledTip: "Inspect **item**",
        TitledTitle: "",
        Pressable: true,
        IsHelp: false,
        BadgeTip: "More **details**",
        PickA: false,
        PickB: true,
        ActiveText: "MovedToB"
    }, "r1") as unknown as FakeElement;
    assert.ok(row1 !== null);

    const r1UntitledBtn = row1.children[0];
    assert.equal(r1UntitledBtn.hasAttribute("data-ui-text-title"), true);
    assert.equal(r1UntitledBtn.getAttribute("aria-label"), null, "TooltipNamedTitledTarget removed aria-label once Title became non-empty");
    assert.equal(appliedProperties.includes("Button.AriaOverride"), true, "static aria-label binding after dynamic aria-label op was not skipped on null");
    assert.equal(appliedProperties.includes("Button.UnrelatedSafeAttr"), false, "unrelated attribute on same component still skipped initial null");

    const r1TitledBtn = row1.children[1];
    assert.equal(r1TitledBtn.hasAttribute("data-ui-text-title"), false);
    assert.equal(r1TitledBtn.getAttribute("aria-label"), "Inspect item", "TooltipNamedUntitledTarget (unmatched on titled prototype) named button once Title became empty");

    const r1Badge = row1.children[2].querySelector(".ui-text__badge")!;
    assert.equal(r1Badge.getAttribute("tabindex"), "0", "ReachableBadgeTarget applied tabindex=0 once data-ui-tooltip-press was toggled on");
    assert.equal(r1Badge.getAttribute("role"), "button");
    assert.equal(r1Badge.getAttribute("aria-label"), "More details");

    const r1ClassComp = row1.children[3];
    assert.equal(r1ClassComp.querySelector(".slot-a")?.textContent, "PaintedA", "slot-a lost .is-target before ActiveText resolved .is-target");
    assert.equal(r1ClassComp.querySelector(".slot-b")?.textContent, "MovedToB", "slot-b gained .is-target and received ActiveText");

    // Row 2 (reusing cached CompiledTemplatePlan):
    // - `untitledProtoBtn`: `UntitledTip = "Icon only"`, `UntitledTitle = null`, `OverrideAria = "Explicit label"` -> `OverrideAria` sets `"Explicit label"`, then `Title = null` runs `tooltip-name` restoring `"Icon only"`, wait: let's test `OverrideAria = null` with `UntitledTitle = null` -> keeps `"Icon only"`!
    // - `captionComp`: `Pressable = true`, `IsHelp = true`, `BadgeTip = "Help words"` -> `:not([data-ui-help-badge])` excludes badge from `tabindex`/`role`/`aria-label`!
    // - `classTargetComp`: `PickA = true`, `PickB = false`, `ActiveText = null` -> dynamic `.is-target` binding MUST NOT skip initial `null`, clearing `"PaintedA"` on `slotA`!
    const row2 = renderer.renderItem(HostId, {
        id: "r2",
        UntitledTip: "Icon only",
        UntitledTitle: null,
        TitledTip: "Has title",
        TitledTitle: "KeepTitle",
        Pressable: true,
        IsHelp: true,
        BadgeTip: "Help words",
        PickA: true,
        PickB: false,
        ActiveText: null
    }, "r2") as unknown as FakeElement;
    assert.ok(row2 !== null);

    assert.equal(row2.children[0].getAttribute("aria-label"), "Icon only", "untitled button retained tooltip aria-label");
    assert.equal(row2.children[1].getAttribute("aria-label"), null, "titled button has no tooltip aria-label");

    const r2Badge = row2.children[2].querySelector(".ui-text__badge")!;
    assert.equal(r2Badge.getAttribute("data-ui-tooltip"), "Help words");
    assert.equal(r2Badge.hasAttribute("tabindex"), false, "help badge excluded from ReachableBadgeTarget");
    assert.equal(r2Badge.hasAttribute("role"), false);
    assert.equal(r2Badge.getAttribute("aria-label"), null);

    const r2ClassComp = row2.children[3];
    assert.equal(r2ClassComp.querySelector(".slot-a")?.textContent, "", "dynamic .is-target binding did not skip initial null and cleared PaintedA");
});

test("CompiledTemplatePlan tracks ancestor and card-header-shown class mutations, fixes Class/Style channel collisions, and skips descendants detached by prior Markup", () => {
    const HostId = 400;
    const RowId = 401;
    const InnerId = 402;
    const CardId = 403;
    const HeaderRegionId = 404;
    const ChannelCompId = 405;
    const MarkupCompId = 406;
    const DetachedChildId = 407;

    // 1. Ancestor class mutation (`RowId` starts with `is-compact`; `InnerId` targets `.is-compact .inner-slot`).
    const innerSlot = withAttributesList(FakeElement.of("inner-slot", {}, "span"));
    innerSlot.textContent = "PaintedInner";
    const innerComp = withAttributesList(FakeElement.of("inner-comp", {
        "data-ui-id": String(InnerId),
        "data-ui-bind-slot": "2"
    })).append(innerSlot);

    // 2. `card-header-shown` on `HeaderRegionId` mutating `ui-card__header--empty` on `CardId`'s `.ui-card__header`,
    // followed by `CardId` operation targeting `.ui-card__header--empty .empty-note`.
    const headerRegion = withAttributesList(FakeElement.of("ui-card__header-text", {
        "data-ui-id": String(HeaderRegionId),
        "data-ui-bind-header-title": "3"
    }));
    const emptyNote = withAttributesList(FakeElement.of("empty-note", {}, "span"));
    emptyNote.textContent = "PaintedEmpty";
    const cardHeader = withAttributesList(FakeElement.of("ui-card__header ui-card__header--empty")).append(
        withAttributesList(FakeElement.of("ui-card__header-main")).append(headerRegion),
        emptyNote
    );
    const cardBody = withAttributesList(FakeElement.of("ui-card__body", {
        "data-ui-bind-empty-note": "4"
    }));
    const cardComp = withAttributesList(FakeElement.of("ui-card", {
        "data-ui-id": String(CardId)
    })).append(cardHeader, cardBody);

    // 3. Channel collision & non-collision checks on `ChannelCompId`:
    //    - Two `Class` bindings sharing `(ChannelCompId, "Chan.BadgeClass")` with unscoped converter (`First = "hot"`, `Second = null`)
    //    - Two distinct `Style` bindings (`--custom-a` and `--custom-b`) both `null` -> neither runs!
    //    - Case-insensitive `Attribute("aria-description")` -> `Attribute("ARIA-DESCRIPTION")` (`null`)
    //    - Case-insensitive `Style("color")` -> `Style("COLOR")` (`null`)
    const channelComp = withAttributesList(FakeElement.of("chan-comp", {
        "data-ui-id": String(ChannelCompId),
        "data-ui-bind-class-a": "5",
        "data-ui-bind-class-b": "6",
        "data-ui-bind-style-a": "7",
        "data-ui-bind-style-b": "8",
        "data-ui-bind-attr-lower": "9",
        "data-ui-bind-attr-upper": "10",
        "data-ui-bind-color-lower": "11",
        "data-ui-bind-color-upper": "12",
        "data-ui-bind-custom-upper": "15"
    }));

    // 4. Prior `Markup` operation outside `[data-ui-items-host]` replacing children that held a later bound descendant!
    const detachedChild = withAttributesList(FakeElement.of("detached-child", {
        "data-ui-id": String(DetachedChildId),
        "data-ui-bind-detached": "14"
    }, "span"));
    const markupBox = withAttributesList(FakeElement.of("markup-box", {
        "data-ui-id": String(MarkupCompId),
        "data-ui-bind-body": "13"
    })).append(detachedChild);

    const rowTemplateRoot = withAttributesList(FakeElement.of("row-root is-compact", {
        "data-ui-id": String(RowId),
        "data-ui-bind-compact": "1"
    })).append(innerComp, cardComp, channelComp, markupBox);

    const fragment = withAttributesList(fakeDocument.createDocumentFragment()).append(rowTemplateRoot);
    const cloneFragment = FakeElement.prototype.cloneNode;
    fragment.cloneNode = function (this: FakeElement, deep?: boolean): FakeElement {
        return withAttributesList(cloneFragment.call(this, deep));
    };

    const templateEl = withAttributesList(FakeElement.of("", { "data-ui-template": "default" }, "template"));
    Object.defineProperty(templateEl, "content", { value: fragment });
    const hostOwner = withAttributesList(FakeElement.of("ui-items-view", { "data-ui-id": String(HostId) })).append(templateEl);
    fakeDocument.body.replaceChildren(hostOwner);

    const metadata = new MetadataIndex(real<WebUIMetadata>({
        propertyDefinitions: [
            {
                propertyId: "Row.Compact",
                componentTypeKey: "row",
                propertyName: "Compact",
                operations: [{ kind: "ToggleClass", name: "is-compact", condition: "IsTrue" }]
            },
            {
                propertyId: "Inner.Slot",
                componentTypeKey: "inner",
                propertyName: "Slot",
                operations: [{ kind: "Text", target: ".is-compact .inner-slot" }]
            },
            {
                propertyId: "Header.Title",
                componentTypeKey: "header",
                propertyName: "Title",
                operations: [
                    { kind: "ToggleAttribute", name: "data-ui-text-title", condition: "HasText" },
                    { kind: "card-header-shown" }
                ]
            },
            {
                propertyId: "Card.EmptyNote",
                componentTypeKey: "card",
                propertyName: "EmptyNote",
                operations: [{ kind: "Text", target: ".ui-card__header--empty .empty-note" }]
            },
            {
                propertyId: "Chan.BadgeClass",
                componentTypeKey: "chan",
                propertyName: "BadgeClass",
                operations: [{ kind: "Class", converter: "unscopedBadge" }]
            },
            {
                propertyId: "Chan.StyleA",
                componentTypeKey: "chan",
                propertyName: "StyleA",
                operations: [{ kind: "Style", name: "--custom-a" }]
            },
            {
                propertyId: "Chan.StyleB",
                componentTypeKey: "chan",
                propertyName: "StyleB",
                operations: [{ kind: "Style", name: "--custom-b" }]
            },
            {
                propertyId: "Chan.AttrLower",
                componentTypeKey: "chan",
                propertyName: "AttrLower",
                operations: [{ kind: "Attribute", name: "aria-description" }]
            },
            {
                propertyId: "Chan.AttrUpper",
                componentTypeKey: "chan",
                propertyName: "AttrUpper",
                operations: [{ kind: "Attribute", name: "ARIA-DESCRIPTION" }]
            },
            {
                propertyId: "Chan.ColorLower",
                componentTypeKey: "chan",
                propertyName: "ColorLower",
                operations: [{ kind: "Style", name: "color" }]
            },
            {
                propertyId: "Chan.ColorUpper",
                componentTypeKey: "chan",
                propertyName: "ColorUpper",
                operations: [{ kind: "Style", name: "COLOR" }]
            },
            {
                propertyId: "Chan.CustomUpper",
                componentTypeKey: "chan",
                propertyName: "CustomUpper",
                operations: [{ kind: "Style", name: "--CUSTOM-A" }]
            },
            {
                propertyId: "Markup.Body",
                componentTypeKey: "markup",
                propertyName: "Body",
                operations: [{ kind: "Markup" }]
            },
            {
                propertyId: "Detached.Text",
                componentTypeKey: "detached",
                propertyName: "Detached",
                operations: [{ kind: "Text" }]
            }
        ],
        bindings: [
            { bindingId: 1, componentId: RowId, propertyId: "Row.Compact", itemTemplate: "Items[].Compact", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 2, componentId: InnerId, propertyId: "Inner.Slot", itemTemplate: "Items[].SlotText", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 3, componentId: HeaderRegionId, propertyId: "Header.Title", itemTemplate: "Items[].HeaderTitle", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 4, componentId: CardId, propertyId: "Card.EmptyNote", itemTemplate: "Items[].EmptyNote", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 5, componentId: ChannelCompId, propertyId: "Chan.BadgeClass", itemTemplate: "Items[].ClassA", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 6, componentId: ChannelCompId, propertyId: "Chan.BadgeClass", itemTemplate: "Items[].ClassB", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 7, componentId: ChannelCompId, propertyId: "Chan.StyleA", itemTemplate: "Items[].StyleA", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 8, componentId: ChannelCompId, propertyId: "Chan.StyleB", itemTemplate: "Items[].StyleB", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 9, componentId: ChannelCompId, propertyId: "Chan.AttrLower", itemTemplate: "Items[].AttrLower", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 10, componentId: ChannelCompId, propertyId: "Chan.AttrUpper", itemTemplate: "Items[].AttrUpper", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 11, componentId: ChannelCompId, propertyId: "Chan.ColorLower", itemTemplate: "Items[].ColorLower", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 12, componentId: ChannelCompId, propertyId: "Chan.ColorUpper", itemTemplate: "Items[].ColorUpper", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 15, componentId: ChannelCompId, propertyId: "Chan.CustomUpper", itemTemplate: "Items[].CustomUpper", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 13, componentId: MarkupCompId, propertyId: "Markup.Body", itemTemplate: "Items[].Body", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] },
            { bindingId: 14, componentId: DetachedChildId, propertyId: "Detached.Text", itemTemplate: "Items[].DetachedText", itemTemplateParameters: [{ kind: "Dynamic", componentId: RowId }] }
        ],
        events: [],
        items: [{ componentId: HostId, fallbackTemplateKey: "default" }],
        itemsFilterSort: [],
        validations: []
    }));

    const converters = new ConverterRegistry();
    converters.register({
        name: "unscopedBadge",
        convert: ({ value }) => value === "hot" ? "badge-hot" : ""
    });

    const realOps = new DomOperationRegistry();
    const appliedProperties: string[] = [];
    const appliedTargets: FakeElement[] = [];
    const trackedOps = {
        apply: (ctx: Parameters<typeof realOps.apply>[0]): void => {
            appliedProperties.push(ctx.resolved.propertyId);
            appliedTargets.push(ctx.target as unknown as FakeElement);
            realOps.apply(ctx);
        }
    };

    const dom = new DomRegistry(real<ParentNode>(fakeDocument.body));
    const templates = new ItemsTemplateRegistry(dom);
    const renderer = new ItemsTemplateRenderer(
        metadata,
        templates,
        real({ converters, rowDecorators: new Map() }),
        trackedOps,
        new PropertyStateStore()
    );

    const row1 = renderer.renderItem(HostId, {
        id: "r1",
        Compact: false,
        SlotText: "ShouldNotLand",
        HeaderTitle: "NonEmptyHeader",
        EmptyNote: "ShouldNotWriteEmptyNote",
        ClassA: "hot",
        ClassB: null,
        StyleA: null,
        StyleB: null,
        AttrLower: "InitialDesc",
        AttrUpper: null,
        ColorLower: "rgb(200, 40, 40)",
        ColorUpper: null,
        Body: "Replaced **markup**",
        DetachedText: "ShouldSkipDetachedChild"
    }, "r1") as unknown as FakeElement;
    assert.ok(row1 !== null);

    // 1. Ancestor `.is-compact` was removed by Binding 1, so child `Inner.Slot` did NOT freeze `.inner-slot` from the prototype.
    assert.equal(row1.querySelector(".inner-slot")?.textContent, "PaintedInner", "child selector depending on mutated ancestor class resolved dynamically");

    // 2. `card-header-shown` removed `ui-card__header--empty` on Card's `.ui-card__header`, so `Card.EmptyNote` did NOT freeze `.empty-note`.
    assert.equal(row1.querySelector(".empty-note")?.textContent, "PaintedEmpty", "Card selector depending on card-header-shown resolved dynamically");

    // 3. `Class` -> `Class` collision ran `ClassB = null` and cleared `badge-hot`; distinct `StyleA`/`StyleB` and case-sensitive `--CUSTOM-A`
    //    skipped initial `null`; case-insensitive `ARIA-DESCRIPTION` and `COLOR` collided (`skipsInitialNull === false`)!
    const r1Chan = row1.children[2];
    assert.equal(r1Chan.classList.contains("badge-hot"), false, "second Class binding collided on :class:* and cleared badge-hot on null");
    assert.equal(appliedProperties.includes("Chan.StyleA"), false, "StyleA skipped initial null");
    assert.equal(appliedProperties.includes("Chan.StyleB"), false, "distinct StyleB also skipped initial null without false :style:* poisoning");
    assert.equal(appliedProperties.includes("Chan.CustomUpper"), false, "case-sensitive CSS custom property --CUSTOM-A did not collide with --custom-a");
    assert.equal(appliedProperties.includes("Chan.AttrUpper"), true, "case-insensitive HTML attribute ARIA-DESCRIPTION collided with aria-description");
    assert.equal(appliedProperties.includes("Chan.ColorUpper"), true, "case-insensitive standard CSS property COLOR collided with color");

    // 4. Child detached by earlier `Markup` outside `[data-ui-items-host]` was never written after detachment.
    assert.equal(appliedProperties.includes("Detached.Text"), false, "binding on element detached by prior Markup was skipped");
    assert.equal(appliedTargets.some(target => !row1.contains(target)), false, "no operation wrote to a detached DOM element");

    // Row 2: flip `Compact = true` and `HeaderTitle = ""` on the cached plan to confirm both dynamic selectors land when matched!
    const row2 = renderer.renderItem(HostId, {
        id: "r2",
        Compact: true,
        SlotText: "LandedCompact",
        HeaderTitle: "",
        EmptyNote: "HeaderIsEmpty"
    }, "r2") as unknown as FakeElement;
    assert.ok(row2 !== null);
    assert.equal(row2.querySelector(".inner-slot")?.textContent, "LandedCompact");
    assert.equal(row2.querySelector(".empty-note")?.textContent, "HeaderIsEmpty");
});

test("ItemsTemplateRenderer applies fallbackValue when an optional or nested item binding path is absent on a custom row model", () => {
    fakeDocument.body.replaceChildren();

    const HostId = 710;
    const RowSlotId = 711;
    const CellRootId = 712;

    const cellTemplateRoot = withAttributesList(FakeElement.of("ui-text", {
        "data-ui-id": String(CellRootId),
        "data-ui-bind-tooltip-image-placement": "3"
    }));
    const fragment = withAttributesList(fakeDocument.createDocumentFragment()).append(cellTemplateRoot);
    const cloneFragment = FakeElement.prototype.cloneNode;
    fragment.cloneNode = function (this: FakeElement, deep?: boolean): FakeElement {
        return withAttributesList(cloneFragment.call(this, deep));
    };

    const cellTemplateEl = withAttributesList(FakeElement.of("", { "data-ui-template": "default" }, "template"));
    Object.defineProperty(cellTemplateEl, "content", { value: fragment });
    const hostRoot = withAttributesList(FakeElement.of("ui-items-view", { "data-ui-id": String(HostId) })).append(cellTemplateEl);
    fakeDocument.body.replaceChildren(hostRoot);

    const metadata = new MetadataIndex(real<WebUIMetadata>({
        propertyDefinitions: [
            {
                propertyId: "Row.TooltipImagePlacement",
                componentTypeKey: "standard.default.row.template",
                propertyName: "TooltipImagePlacement",
                operations: [{ kind: "Attribute", name: "data-ui-tooltip-image-placement", converter: "tooltipImagePlacementAttribute" }]
            },
            {
                propertyId: "Row.TooltipPlacement",
                componentTypeKey: "standard.default.row.template",
                propertyName: "TooltipPlacement",
                operations: [{ kind: "Attribute", name: "data-ui-tooltip-placement", converter: "popupPlacementAttribute" }]
            }
        ],
        bindings: [
            {
                bindingId: 1,
                componentId: RowSlotId,
                propertyId: "Row.TooltipImagePlacement",
                optional: true,
                itemTemplate: "Rows[].TooltipImagePlacement",
                itemTemplateParameters: [{ kind: "Dynamic", componentId: RowSlotId }],
                fallbackValue: "Top"
            },
            {
                bindingId: 2,
                componentId: RowSlotId,
                propertyId: "Row.TooltipPlacement",
                optional: true,
                itemTemplate: "Rows[].Meta.Placement",
                itemTemplateParameters: [{ kind: "Dynamic", componentId: RowSlotId }],
                fallbackValue: "Right"
            },
            {
                bindingId: 3,
                componentId: CellRootId,
                propertyId: "Row.TooltipImagePlacement",
                optional: true,
                itemTemplate: "Rows[].Meta.ImagePlacement",
                itemTemplateParameters: [{ kind: "Dynamic", componentId: CellRootId }],
                fallbackValue: "Top"
            }
        ],
        events: [],
        items: [{ componentId: HostId, fallbackTemplateKey: "default" }],
        itemsFilterSort: [],
        validations: []
    }));

    const dom = new DomRegistry(real<ParentNode>(fakeDocument.body));
    const templates = new ItemsTemplateRegistry(dom);
    const renderer = new ItemsTemplateRenderer(
        metadata,
        templates,
        real({ converters: new ConverterRegistry(), rowDecorators: new Map() }),
        new DomOperationRegistry(),
        new PropertyStateStore()
    );

    const customStampedRow = withAttributesList(FakeElement.of("ui-table__row", {
        "data-ui-id": String(RowSlotId),
        "data-ui-bind-tooltip-image-placement": "1",
        "data-ui-bind-tooltip-placement": "2"
    }));
    renderer.populateElement(real(customStampedRow), { id: "r1", name: "Alloy" }, RowSlotId, []);
    assert.equal(customStampedRow.getAttribute("data-ui-tooltip-image-placement"), "top");
    assert.equal(customStampedRow.getAttribute("data-ui-tooltip-placement"), "right");

    const customClonedCell = renderer.renderItem(HostId, { id: "r1", name: "Alloy" }, "r1") as unknown as FakeElement;
    assert.ok(customClonedCell !== null);
    assert.equal(customClonedCell.getAttribute("data-ui-tooltip-image-placement"), "top");

    const explicitStartRow = withAttributesList(FakeElement.of("ui-table__row", {
        "data-ui-id": String(RowSlotId),
        "data-ui-bind-tooltip-image-placement": "1",
        "data-ui-bind-tooltip-placement": "2"
    }));
    renderer.populateElement(real(explicitStartRow), { id: "r2", tooltipImagePlacement: "Start", meta: { placement: "Bottom" } }, RowSlotId, []);
    assert.equal(explicitStartRow.hasAttribute("data-ui-tooltip-image-placement"), false);
    assert.equal(explicitStartRow.getAttribute("data-ui-tooltip-placement"), "bottom");

    const explicitStartCell = renderer.renderItem(HostId, { id: "r2", meta: { imagePlacement: "Start" } }, "r2") as unknown as FakeElement;
    assert.ok(explicitStartCell !== null);
    assert.equal(explicitStartCell.hasAttribute("data-ui-tooltip-image-placement"), false);
});
