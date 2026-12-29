// TabsComponent and TabsViewComponent with `data-ui-address-key`: seed from the initial URL query, merge non-default tab changes
// into the query string, remove the query parameter when returning to the default tab, and follow popstate revisits without echoing.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

class SimpleEvent {
    public readonly type: string;
    public readonly bubbles: boolean;
    public target: unknown = null;
    public defaultPrevented = false;

    public constructor(type: string, init?: { readonly bubbles?: boolean }) {
        this.type = type;
        this.bubbles = init?.bubbles ?? false;
    }

    public preventDefault(): void {
        this.defaultPrevented = true;
    }

    public stopPropagation(): void {
    }
}

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, innerWidth: 1280, innerHeight: 900 },
    getComputedStyle: () => ({ display: "flex", transform: "none", filter: "none", perspective: "none", getPropertyValue: () => "" }),
    MutationObserver: class {
        public observe(): void {
        }

        public disconnect(): void {
        }
    },
    ResizeObserver: class {
        public observe(): void {
        }

        public unobserve(): void {
        }
    },
    Event: SimpleEvent,
    KeyboardEvent: SimpleEvent,
    CustomEvent: SimpleEvent,
    DragEvent: SimpleEvent
});

const { TabsEngine } = await import("../src/interactions/tabs-engine.ts");
const { TabsViewEngine } = await import("../src/interactions/tabs-view-engine.ts");
const { readQueryParameters } = await import("../src/effects/address-history.ts");

type FakeAddress = {
    search: string;
    readonly patches: Readonly<Record<string, unknown>>[];
    readonly sync: {
        readonly search: () => string;
        readonly mergeQuery: (patch: Readonly<Record<string, unknown>>) => void;
    };
};

function createFakeAddress(initialSearch = ""): FakeAddress {
    const patches: Readonly<Record<string, unknown>>[] = [];
    const state: FakeAddress = {
        search: initialSearch,
        patches,
        sync: {
            search: () => state.search,
            mergeQuery: patch => {
                patches.push(patch);
                const params = new URLSearchParams(state.search);

                for (const [key, value] of Object.entries(patch)) {
                    params.delete(key);

                    if (typeof value === "string")
                        params.set(key, value);
                }

                const next = params.toString();
                state.search = next.length > 0 ? `?${next}` : "";
            }
        }
    };

    return state;
}

function buildTabsStrip(addressKey: string, defaultTab?: string): {
    readonly root: FakeElement;
    readonly headers: readonly FakeElement[];
    readonly pages: readonly FakeElement[];
} {
    const headers = ["overview", "metrics", "logs"].map(key => {
        const button = FakeElement.of("ui-tab-caption", { "data-ui-tab-key": key }, "button");
        button.rect = { left: 0, top: 0, width: 80, height: 32 };
        return button;
    });
    const pages = ["overview", "metrics", "logs"].map(key => FakeElement.of("ui-tabs__page", { "data-ui-tab-page": key }));
    const strip = FakeElement.of("ui-tabs__strip").append(...headers);
    strip.rect = { left: 0, top: 0, width: 400, height: 32 };

    const attrs: Record<string, string> = {
        "data-ui-address-key": addressKey,
        "data-ui-tabs-selected": defaultTab ?? "overview"
    };

    if (defaultTab !== undefined)
        attrs["data-ui-tabs-default"] = defaultTab;

    const root = FakeElement.of("ui-tabs", attrs).append(strip, ...pages);
    return { root, headers, pages };
}

function buildTabsViewStrip(addressKey: string): {
    readonly root: FakeElement;
    readonly items: readonly FakeElement[];
    readonly labels: readonly FakeElement[];
    readonly pages: readonly FakeElement[];
} {
    const labels: FakeElement[] = [];
    const pages: FakeElement[] = [];
    const items: FakeElement[] = [];
    const wrappers = ["inbox", "sent"].map(key => {
        const label = FakeElement.of("ui-tab-item__label", { role: "tab" }, "button");
        const caption = FakeElement.of("ui-tab-item__caption").append(label);
        caption.rect = { left: 0, top: 0, width: 80, height: 32 };

        const page = FakeElement.of("ui-tab-item__page");
        page.rect = { left: 0, top: 32, width: 400, height: 200 };

        const item = FakeElement.of("ui-tab-item").append(caption, page);
        const wrapper = FakeElement.of("ui-tabs-view__item", { "data-ui-key": key }).append(item);

        labels.push(label);
        pages.push(page);
        items.push(item);
        return wrapper;
    });

    const tablist = FakeElement.of("ui-tabs-view__tablist", { role: "tablist" });
    const host = FakeElement.of("ui-tabs-view__host", { "data-ui-items-host": "" }).append(...wrappers);
    host.rect = { left: 0, top: 0, width: 400, height: 232 };

    const root = FakeElement.of("ui-tabs-view", {
        "data-ui-address-key": addressKey,
        "data-ui-tabs-selected": "inbox"
    }).append(tablist, host);

    return { root, items, labels, pages };
}

test("TabsEngine seeds from query, merges non-default selections, clears default tab, and revisits history without echoing", () => {
    const address = createFakeAddress("?keep=1&section=logs");
    const { root, headers, pages } = buildTabsStrip("section", "metrics");
    const host = FakeElement.of("host").append(root);

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(host);

    const listeners = new Map<string, ((event: SimpleEvent) => void)[]>();
    Object.assign(host, {
        addEventListener: (type: string, handler: (event: SimpleEvent) => void) => {
            const list = listeners.get(type) ?? [];
            list.push(handler);
            listeners.set(type, list);
        },
        removeEventListener: () => undefined
    });

    const engine = new TabsEngine({ root: real<ParentNode>(host), address: address.sync });

    assert.equal(root.getAttribute("data-ui-tabs-selected"), "logs");
    assert.deepEqual(pages.map(page => (page as unknown as { hidden: boolean }).hidden), [true, true, false]);
    assert.equal(address.search, "?keep=1&section=logs");

    // Clicking the authored default tab ("metrics") removes `section` while keeping `keep=1`.
    const clickMetrics = new SimpleEvent("click", { bubbles: true });
    clickMetrics.target = headers[1];
    for (const handler of listeners.get("click") ?? [])
        handler(clickMetrics);

    assert.equal(root.getAttribute("data-ui-tabs-selected"), "metrics");
    assert.equal(address.search, "?keep=1");

    // Clicking a non-default tab ("overview", when authored default is "metrics") writes `section=overview`.
    const clickOverview = new SimpleEvent("click", { bubbles: true });
    clickOverview.target = headers[0];
    for (const handler of listeners.get("click") ?? [])
        handler(clickOverview);

    assert.equal(root.getAttribute("data-ui-tabs-selected"), "overview");
    assert.equal(address.search, "?keep=1&section=overview");

    // Revisiting a history entry where `section` is absent restores the authored default ("metrics") without calling mergeQuery.
    const patchesBeforeRevisit = address.patches.length;
    engine.revisitAddress(readQueryParameters("?keep=1"));

    assert.equal(root.getAttribute("data-ui-tabs-selected"), "metrics");
    assert.equal(address.patches.length, patchesBeforeRevisit);

    // syncInitialAddress overrides a hydrated bound value only when the key was explicitly present in the initial URL.
    root.setAttribute("data-ui-tabs-selected", "overview");
    engine.syncInitialAddress(readQueryParameters("?keep=1"));
    assert.equal(root.getAttribute("data-ui-tabs-selected"), "overview");

    engine.syncInitialAddress(readQueryParameters("?keep=1&section=logs"));
    assert.equal(root.getAttribute("data-ui-tabs-selected"), "logs");

    // Repeated query keys take the first value, matching URLSearchParams.get() and server scalar binding.
    engine.syncInitialAddress(readQueryParameters("?section=overview&section=logs"));
    assert.equal(root.getAttribute("data-ui-tabs-selected"), "overview");

    engine.revisitAddress(readQueryParameters("?section=logs&section=overview"));
    assert.equal(root.getAttribute("data-ui-tabs-selected"), "logs");
});

test("TabsViewEngine seeds from query, updates query on tab click, clears on first tab, and revisits history without echoing", () => {
    const address = createFakeAddress("?box=sent");
    const { root, labels, pages } = buildTabsViewStrip("box");
    const host = FakeElement.of("host").append(root);

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(host);

    const listeners = new Map<string, ((event: SimpleEvent) => void)[]>();
    Object.assign(host, {
        addEventListener: (type: string, handler: (event: SimpleEvent) => void) => {
            const list = listeners.get(type) ?? [];
            list.push(handler);
            listeners.set(type, list);
        },
        removeEventListener: () => undefined
    });

    const engine = new TabsViewEngine({ root: real<ParentNode>(host), address: address.sync });

    assert.equal(root.getAttribute("data-ui-tabs-selected"), "sent");
    assert.deepEqual(pages.map(page => (page as unknown as { hidden: boolean }).hidden), [true, false]);

    // Clicking the first tab ("inbox", default) removes `box` from the query string.
    const clickInbox = new SimpleEvent("click", { bubbles: true });
    clickInbox.target = labels[0];
    for (const handler of listeners.get("click") ?? [])
        handler(clickInbox);

    assert.equal(root.getAttribute("data-ui-tabs-selected"), "inbox");
    assert.equal(address.search, "");

    // Revisiting `?box=sent` restores "sent" without echoing back into mergeQuery.
    const patchesBeforeRevisit = address.patches.length;
    engine.revisitAddress({ box: "sent" });

    assert.equal(root.getAttribute("data-ui-tabs-selected"), "sent");
    assert.equal(address.patches.length, patchesBeforeRevisit);
});
