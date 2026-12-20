import assert from "node:assert/strict";
import test from "node:test";
import { MetadataIndex } from "../src/metadata/metadata-index.ts";
import type { WebUIMetadata } from "../src/metadata/metadata-types.ts";
import {
    clearMetadataBaselineCache,
    loadWebUIMetadataAsync,
    mergeWebUIMetadata,
    parseWebUIMetadataJson,
    readWebUIMetadata
} from "../src/runtime/metadata-reader.ts";
import { FakeElement } from "./fake-dom.ts";

function makeMetadataRoot(json: string, refHref?: string): ParentNode {
    const root = new FakeElement("body");
    const script = new FakeElement("script");
    script.setAttribute("type", "application/json");
    script.setAttribute("data-ui-metadata", "");

    if (refHref !== undefined)
        script.setAttribute("data-ui-metadata-ref", refHref);

    script.textContent = json;
    root.append(script);
    return root as unknown as ParentNode;
}

test("compact metadata v2 decodes all sections and rejects non-v2 payloads", () => {
    const expected: WebUIMetadata = {
        propertyDefinitions: [
            {
                propertyId: "p1",
                componentTypeKey: "standard.actions.button",
                propertyName: "Title",
                operations: [
                    { kind: "Text", target: ".ui-button__label", optional: true }
                ],
                translatable: true
            },
            {
                propertyId: "p2",
                componentTypeKey: "standard.inputs.text-input",
                propertyName: "Value",
                operations: [
                    {
                        kind: "Attribute",
                        target: "input",
                        name: "value",
                        converter: "toString",
                        condition: "HasText",
                        value: "fallback",
                        optional: true,
                        convertsNull: true
                    }
                ]
            }
        ],
        bindings: [
            { bindingId: 10, componentId: 100, propertyId: "p1" },
            {
                bindingId: 12,
                componentId: 200,
                propertyId: "p2",
                mode: "TwoWay",
                dynamicParameterComponentIds: [50],
                itemTemplate: "Items[].Name",
                itemTemplateParameters: [
                    { kind: "Dynamic", componentId: 50 },
                    { kind: "Fixed", value: "default" }
                ],
                optional: true,
                fallbackValue: "",
                content: true
            }
        ],
        events: [
            { eventId: 1, componentId: 100, eventName: "click", dynamicParameterComponentIds: [] },
            { eventId: 2, componentId: 200, eventName: "change", dynamicParameterComponentIds: [50], showsPending: false }
        ],
        interactions: [
            {
                sourceKind: "Event",
                source: null,
                sourceEvent: { componentId: 100, eventName: "click", rowKey: "row-1" },
                target: { componentId: 200, propertyId: "p2", dynamicParameterComponentIds: [50] },
                actionKind: "Effect",
                effect: { kind: "OpenDialog", dialogKey: "settings" },
                operator: "Equal",
                value: "ok",
                trueValue: 1,
                falseValue: 0
            }
        ],
        validations: [
            {
                target: { componentId: 200, propertyId: "p2" },
                trigger: "Change",
                operator: "Required",
                value: null,
                valueSource: { componentId: 100 },
                severity: "Error",
                message: { key: "validation.required" }
            }
        ],
        validationTargets: [
            { componentId: 200, message: { componentId: 300, propertyId: "p1" } }
        ],
        exposedProperties: [
            { componentId: 200, propertyId: "p2", content: true }
        ],
        items: [
            { componentId: 50, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item" }
        ],
        itemsFilterSort: [
            { componentId: 50, filters: [], sorts: [] }
        ],
        itemValues: [
            { componentId: 50, dynamicParameters: ["group-a"], items: [{ key: "1", item: { id: "1" } }] }
        ],
        words: [
            { componentId: 100, propertyId: "p1", key: "button.save" },
            { componentId: 200, propertyId: "p1", dynamicParameters: ["row-1"], key: { key: "item.count", args: { n: 2 } } }
        ],
        compileWarnings: ["Binding 'Missing' not found"],
        componentTypes: ["standard.actions.button", "standard.inputs.text-input"]
    };

    const v2Json = JSON.stringify({
        v: 2,
        s: [
            "p1",
            "standard.actions.button",
            "Title",
            "Text",
            ".ui-button__label",
            "p2",
            "standard.inputs.text-input",
            "Value",
            "Attribute",
            "input",
            "value",
            "toString",
            "HasText",
            "fallback",
            "TwoWay",
            "Items[].Name",
            "Dynamic",
            "Fixed",
            "click",
            "change",
            "Event",
            "Effect",
            "Equal",
            "Change",
            "Required",
            "Error",
            "button.save"
        ],
        d: [[50]],
        p: [[[16, 50], [17, null, "default"]]],
        pd: [
            [0, 1, 2, [[3, 4, -1, -1, -1, -1, 1]], 1],
            [5, 6, 7, [[8, 9, 10, 11, 12, 13, 3]]]
        ],
        b: [
            [10, 100, 0],
            [12, 200, 5, 14, 3, 0, 15, 0, ""]
        ],
        e: [
            [1, 100, 18],
            [2, 200, 19, 0, 1]
        ],
        ix: [
            [20, 21, 22, null, [100, 18, "row-1"], [200, 5, 0], { kind: "OpenDialog", dialogKey: "settings" }, "ok", 1, 0]
        ],
        vl: [
            [200, 5, 23, 24, 25, { key: "validation.required" }, null, 100]
        ],
        vt: [
            [200, 300, 0]
        ],
        ep: [
            [200, 5, 1]
        ],
        it: [
            { componentId: 50, itemWrapperElementName: "div", itemWrapperClassName: "ui-items-view__item" }
        ],
        fs: [
            { componentId: 50, filters: [], sorts: [] }
        ],
        iv: [
            [50, [{ key: "1", item: { id: "1" } }], ["group-a"]]
        ],
        w: [
            [100, 0, 26],
            [200, 0, { key: "item.count", args: { n: 2 } }, ["row-1"]]
        ],
        compileWarnings: ["Binding 'Missing' not found"],
        ct: ["standard.actions.button", "standard.inputs.text-input"]
    });

    const decodedV2 = readWebUIMetadata(makeMetadataRoot(v2Json));

    assert.deepEqual(decodedV2, expected);
    assert.throws(() => parseWebUIMetadataJson("{\"propertyDefinitions\":[]}"), /Unsupported view metadata format/);

    const index = new MetadataIndex(decodedV2);
    assert.equal(index.getBindingById(12)?.itemTemplate, "Items[].Name");
    assert.equal(index.getEvent(200, "change")?.showsPending, false);
    assert.equal(index.getWords().length, 2);
});

test("loadWebUIMetadataAsync caches immutable baselines in memory, deduplicates in-flight fetches, and merges inline deltas", async () => {
    clearMetadataBaselineCache();

    const baselinePayload = JSON.stringify({
        v: 2,
        s: ["p1", "standard.contents.text", "Title", "Text", "hello.world"],
        pd: [[0, 1, 2, [[3]], 1]],
        b: [[1, 10, 0]],
        w: [[10, 0, 4]]
    });

    let fetchCount = 0;
    const requestedUrls: string[] = [];
    const fakeFetch: typeof fetch = async (input, init) => {
        fetchCount++;
        requestedUrls.push(String(input));
        assert.equal(init?.mode, "cors");
        assert.equal(init?.credentials, "include");
        return new Response(baselinePayload, { status: 200 });
    };

    const deltaPayload = JSON.stringify({
        v: 2,
        s: ["p1", "extra.word"],
        iv: [[20, [{ key: "k1", item: { title: "One" } }]]],
        w: [[12, 0, 1]]
    });

    const firstRoot = makeMetadataRoot(deltaPayload, "/_ne/views/0123456789abcdef01234567.meta.json");
    const emptyDeltaRoot = makeMetadataRoot("{}", "/_ne/views/0123456789abcdef01234567.meta.json");

    const [mergedFirst, unmodifiedParallel] = await Promise.all([
        loadWebUIMetadataAsync(firstRoot, undefined, fakeFetch),
        loadWebUIMetadataAsync(emptyDeltaRoot, undefined, fakeFetch)
    ]);

    assert.equal(fetchCount, 1);
    assert.deepEqual(requestedUrls, ["/_ne/views/0123456789abcdef01234567.meta.json"]);
    assert.equal(mergedFirst.words?.length, 2);
    assert.equal(mergedFirst.itemValues?.length, 1);
    assert.equal(unmodifiedParallel.words?.length, 1);
    assert.equal(unmodifiedParallel.itemValues?.length, 0);

    // Subsequent call hits the in-memory baseline cache with zero network requests and zero-copy baseline return on empty delta.
    const cachedSecond = await loadWebUIMetadataAsync(emptyDeltaRoot, undefined, fakeFetch);
    assert.equal(fetchCount, 1);
    assert.equal(cachedSecond, unmodifiedParallel);
    assert.equal(mergeWebUIMetadata(unmodifiedParallel, parseWebUIMetadataJson("{}")), unmodifiedParallel);

    clearMetadataBaselineCache();
});
