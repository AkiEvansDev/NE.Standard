import assert from "node:assert/strict";
import test from "node:test";
import { CleanupScope, listen, registerRuntimeCleanup, trackObserver, withoutRuntimeCleanup } from "../src/runtime/cleanup-scope.ts";

class CustomTarget {
    public readonly listeners = new Map<string, Set<EventListenerOrEventListenerObject>>();

    public addEventListener(type: string, listener: EventListenerOrEventListenerObject): void {
        let bucket = this.listeners.get(type);

        if (bucket === undefined) {
            bucket = new Set();
            this.listeners.set(type, bucket);
        }

        bucket.add(listener);
    }

    public removeEventListener(type: string, listener: EventListenerOrEventListenerObject): void {
        this.listeners.get(type)?.delete(listener);
    }
}

test("CleanupScope removes explicit listeners and tracked observers in reverse order without mutating global prototypes", () => {
    const scope = new CleanupScope();
    const eventTarget = new EventTarget();
    const customTarget = new CustomTarget();
    const singletonTarget = new CustomTarget();
    const order: string[] = [];
    let fired = 0;
    let disconnects = 0;

    const originalAddEventListener = EventTarget.prototype.addEventListener;
    const previousMutationObserver = (globalThis as { MutationObserver?: { prototype?: { observe?: unknown } } }).MutationObserver;

    class MockMutationObserver {
        public observe(): void {
        }

        public disconnect(): void {
            disconnects++;
            order.push("observer");
        }
    }

    const originalObserve = MockMutationObserver.prototype.observe;
    (globalThis as { MutationObserver?: unknown }).MutationObserver = MockMutationObserver;

    try {
        scope.run(() => {
            assert.equal(EventTarget.prototype.addEventListener, originalAddEventListener, "EventTarget.prototype.addEventListener is never monkey-patched");
            assert.equal(MockMutationObserver.prototype.observe, originalObserve, "MutationObserver.prototype.observe is never monkey-patched");

            listen(eventTarget, "ping", () => {
                fired++;
            });
            listen(customTarget, "custom", () => undefined);

            const observer = trackObserver(new MockMutationObserver());
            trackObserver(observer);
            observer.observe();
            observer.observe();

            registerRuntimeCleanup(() => order.push("explicit-1"));
            registerRuntimeCleanup(() => order.push("explicit-2"));

            withoutRuntimeCleanup(() => {
                listen(singletonTarget, "keep", () => undefined);
            });
        });

        eventTarget.dispatchEvent(new Event("ping"));
        assert.equal(fired, 1);
        assert.equal(customTarget.listeners.get("custom")?.size, 1);
        assert.equal(singletonTarget.listeners.get("keep")?.size, 1);

        scope.dispose();

        eventTarget.dispatchEvent(new Event("ping"));
        assert.equal(fired, 1, "EventTarget listener was removed on dispose");
        assert.equal(customTarget.listeners.get("custom")?.size, 0, "custom target listener was removed on dispose");
        assert.equal(singletonTarget.listeners.get("keep")?.size, 1, "withoutRuntimeCleanup listener stays alive");
        assert.equal(disconnects, 1, "observer registered twice disconnects once");
        assert.deepEqual(order, ["explicit-2", "explicit-1", "observer"], "cleanups run in reverse registration order");
    }
    finally {
        (globalThis as { MutationObserver?: unknown }).MutationObserver = previousMutationObserver;
    }
});
