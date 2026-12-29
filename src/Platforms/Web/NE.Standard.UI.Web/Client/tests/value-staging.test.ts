// Which values travel beside the hub — past 8 KB of JSON, counted in UTF-8 bytes rather than characters — and how a value the server
// staged is fetched back into its update.

import assert from "node:assert/strict";
import test from "node:test";

import { GzipValueBytes, LargeValueBytes, fetchStagedValuesAsync, hasStagedValues, largeValueBody, stageValueAsync } from "../src/transport/value-staging.ts";

test("a value within the threshold goes inline", () => {
    assert.equal(largeValueBody("short"), null);
    assert.equal(largeValueBody(undefined), null);
    // The JSON string's two quotes bring it to the threshold exactly.
    assert.equal(largeValueBody("x".repeat(LargeValueBytes - 2)), null);
});

test("a value past the threshold is staged as its JSON", () => {
    const body = largeValueBody("x".repeat(LargeValueBytes - 1));

    assert.notEqual(body, null);
    assert.equal(new TextDecoder().decode(body!), JSON.stringify("x".repeat(LargeValueBytes - 1)));
});

test("the threshold is bytes, so a text of fewer characters in a wider script is staged", () => {
    // Cyrillic is two bytes a character: half the threshold in characters is past it in bytes.
    assert.notEqual(largeValueBody("я".repeat(LargeValueBytes / 2)), null);
});

test("an object is measured by its whole JSON", () => {
    const nodes = Array.from({ length: 200 }, (_, index) => ({ id: `node-${index}`, x: index, y: index, title: "A node" }));

    assert.notEqual(largeValueBody({ nodes }), null);
});

test("a change set naming no staged value is left as it is", async () => {
    const changes = { updates: [{ kind: "Value", address: {}, value: "short" }] };

    assert.equal(hasStagedValues(changes as never), false);
    assert.equal(await fetchStagedValuesAsync(changes as never), changes);
});

test("a staged value is fetched into its update, and the token is gone", async () => {
    const original = globalThis.fetch;
    const asked: string[] = [];

    globalThis.fetch = (async (url: string) => {
        asked.push(url);
        return new Response(JSON.stringify("a large text"), { status: 200, headers: { "Content-Type": "application/json" } });
    }) as typeof fetch;

    try {
        const changes = { updates: [{ kind: "Value", address: {}, valueToken: "abc" }, { kind: "Value", address: {}, value: 1 }] };
        const resolved = await fetchStagedValuesAsync(changes as never);

        assert.equal(hasStagedValues(changes as never), true);
        assert.deepEqual(asked, ["/_ne/values/abc"]);
        assert.deepEqual(resolved?.updates, [{ kind: "Value", address: {}, value: "a large text" }, { kind: "Value", address: {}, value: 1 }]);
    }
    finally {
        globalThis.fetch = original;
    }
});

test("staged collection items are fetched into their collection update, and itemsToken is gone", async () => {
    const original = globalThis.fetch;
    const asked: string[] = [];
    const stagedItems = [{ key: "1", item: { title: "Row 1" } }, { key: "2", item: { title: "Row 2" } }];

    globalThis.fetch = (async (url: string) => {
        asked.push(url);
        return new Response(JSON.stringify(stagedItems), { status: 200, headers: { "Content-Type": "application/json" } });
    }) as typeof fetch;

    try {
        const changes = { updates: [{ kind: "CollectionChange", action: "Insert", component: { id: 7 }, items: [], itemsToken: "rows-token" }] };
        const resolved = await fetchStagedValuesAsync(changes as never, "tab-1");

        assert.equal(hasStagedValues(changes as never), true);
        assert.deepEqual(asked, ["/_ne/values/rows-token?instance=tab-1"]);
        assert.deepEqual(resolved?.updates, [{ kind: "CollectionChange", action: "Insert", component: { id: 7 }, items: stagedItems }]);
    }
    finally {
        globalThis.fetch = original;
    }
});

test("a staged value is fetched as the connection it was sent to, so the read is that tab's own", async () => {
    const original = globalThis.fetch;
    const asked: string[] = [];

    globalThis.fetch = (async (url: string) => {
        asked.push(url);
        return new Response(JSON.stringify("a large text"), { status: 200, headers: { "Content-Type": "application/json" } });
    }) as typeof fetch;

    try {
        await fetchStagedValuesAsync({ updates: [{ kind: "Value", address: {}, valueToken: "abc" }] } as never, "connection 1");

        assert.deepEqual(asked, ["/_ne/values/abc?instance=connection%201"]);
    }
    finally {
        globalThis.fetch = original;
    }
});

test("a staged value that never arrives fails once its time is up, rather than holding every change set behind it", async () => {
    const original = globalThis.fetch;

    globalThis.fetch = ((_url: string, init?: RequestInit) => new Promise<Response>((_resolve, reject) => {
        init?.signal?.addEventListener("abort", () => reject(init.signal?.reason));
    })) as typeof fetch;

    // The timeout's own timer does not hold the process open, and the stand-in fetch holds nothing: without this, a runner may end
    // the test as pending before the time is up.
    const alive = setTimeout(() => { }, 60_000);

    try {
        const changes = { updates: [{ kind: "Value", address: {}, valueToken: "abc" }] };

        await assert.rejects(fetchStagedValuesAsync(changes as never, null, 10));
    }
    finally {
        clearTimeout(alive);
        globalThis.fetch = original;
    }
});

test("stageValueAsync sends raw JSON up to 16 KB and gzip-compresses larger compressible payloads", async () => {
    const original = globalThis.fetch;
    const calls: { readonly headers: Record<string, string>; readonly byteLength: number }[] = [];

    globalThis.fetch = (async (_url: string, init?: RequestInit) => {
        const rawHeaders = (init?.headers ?? {}) as Record<string, string>;
        const body = init?.body as Uint8Array;
        calls.push({ headers: rawHeaders, byteLength: body.byteLength });
        return new Response(JSON.stringify({ token: "tok-1" }), { status: 200, headers: { "Content-Type": "application/json" } });
    }) as typeof fetch;

    try {
        const belowGzip = largeValueBody("x".repeat(LargeValueBytes + 64))!;
        const aboveGzip = largeValueBody("x".repeat(GzipValueBytes + 2048))!;

        assert.equal(await stageValueAsync(belowGzip), "tok-1");
        assert.equal(await stageValueAsync(aboveGzip), "tok-1");

        assert.equal(calls.length, 2);
        assert.equal(calls[0].headers["Content-Encoding"], undefined);
        assert.equal(calls[0].byteLength, belowGzip.byteLength);
        assert.equal(calls[1].headers["Content-Encoding"], "gzip");
        assert.equal(calls[1].byteLength < aboveGzip.byteLength, true);
    }
    finally {
        globalThis.fetch = original;
    }
});

test("applyStagedOrImmediateChanges and attachWithRetryAsync stop cleanly when disposed mid-flight", async () => {
    const { applyStagedOrImmediateChanges } = await import("../src/transport/inbound-order.ts");
    const { attachWithRetryAsync } = await import("../src/transport/attach-retry.ts");
    const original = globalThis.fetch;
    const originalWarn = console.warn;
    console.warn = () => undefined;

    try {
        let disposed = false;
        let beforeCalls = 0;
        let appliedCalls = 0;
        let attachCalls = 0;
        let resolveFetch!: (response: Response) => void;
        let markFetchStarted!: () => void;
        let fetchStarted = new Promise<void>(resolve => { markFetchStarted = resolve; });
        let inbound: Promise<void> | null = null;

        globalThis.fetch = () => new Promise<Response>(resolve => {
            resolveFetch = resolve;
            markFetchStarted();
        });

        const pendingOk = applyStagedOrImmediateChanges(
            { updates: [{ kind: "Value", address: {}, valueToken: "tok-disposed" }] } as never,
            () => { beforeCalls++; },
            "rt-1",
            inbound,
            next => { inbound = next; },
            "inst-1",
            () => true,
            () => { appliedCalls++; },
            { followAnswered: () => undefined },
            async () => { attachCalls++; },
            () => disposed
        );

        await fetchStarted;
        disposed = true;
        resolveFetch(new Response(JSON.stringify("late-payload"), { status: 200 }));
        await pendingOk;

        assert.equal(beforeCalls, 0);
        assert.equal(appliedCalls, 0);
        assert.equal(attachCalls, 0);

        // Rejection while disposed must not trigger re-attach on a dead runtime either.
        let rejectFetch!: (error: Error) => void;
        disposed = false;
        inbound = null;
        fetchStarted = new Promise<void>(resolve => { markFetchStarted = resolve; });
        globalThis.fetch = () => new Promise<Response>((_resolve, reject) => {
            rejectFetch = reject;
            markFetchStarted();
        });

        const pendingFail = applyStagedOrImmediateChanges(
            { updates: [{ kind: "Value", address: {}, valueToken: "tok-fail" }] } as never,
            () => { beforeCalls++; },
            "rt-1",
            inbound,
            next => { inbound = next; },
            "inst-1",
            () => true,
            () => { appliedCalls++; },
            { followAnswered: () => undefined },
            async () => { attachCalls++; },
            () => disposed
        );

        await fetchStarted;
        disposed = true;
        rejectFetch(new Error("404 staged token gone"));
        await pendingFail;

        assert.equal(beforeCalls, 0);
        assert.equal(appliedCalls, 0);
        assert.equal(attachCalls, 0);

        // Disposing during retry delay stops attachWithRetryAsync before a second transport.attachAsync call.
        let retryDisposed = false;
        let transportAttachCalls = 0;
        const retryResult = await attachWithRetryAsync(
            async () => {
                transportAttachCalls++;
                throw new Error("transient hub error");
            },
            () => false,
            [50, 100],
            async () => {
                retryDisposed = true;
            },
            () => retryDisposed
        );

        assert.equal(retryResult, null);
        assert.equal(transportAttachCalls, 1);
    }
    finally {
        console.warn = originalWarn;
        globalThis.fetch = original;
    }
});
