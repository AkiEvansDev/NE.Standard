// Below the medium breakpoint (`core/runtime.less`) the document scrolls rather than `[data-ui-region="content"]`, so an unbounded
// virtualized or windowed items host grows with its spacers (`scrollHeight === clientHeight > window.innerHeight`) and is scrolled by
// `window` instead of its own scroll box.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeInput, fakeDocument, installFakeDom, real } from "./fake-dom.ts";
import type { ItemsVirtualizationEngineOptions } from "../src/items/items-virtualization-engine.ts";

let windowScrollY = 0;

installFakeDom({
    window: {
        get innerHeight(): number {
            return 800;
        },
        get scrollY(): number {
            return windowScrollY;
        },
        scrollX: 0,
        scrollTo: (_x: number, y: number) => {
            windowScrollY = y;
        },
        addEventListener: () => undefined,
        setTimeout: () => 0,
        clearTimeout: () => undefined,
        requestAnimationFrame: () => 0
    },
    getComputedStyle: (element: FakeElement) => ({
        overflowY: element.hasAttribute("data-ui-items-host") ? "auto" : "visible",
        rowGap: "0px",
        columnGap: "0px",
        paddingTop: "0px",
        paddingLeft: "0px",
        paddingRight: "0px",
        getPropertyValue: () => ""
    }),
    MutationObserver: class {
        public observe(): void {
        }
    }
});

const { ItemsVirtualizationEngine } = await import("../src/items/items-virtualization-engine.ts");
const { ItemsWindowEngine } = await import("../src/items/items-window-engine.ts");

test("an unbounded virtualized list scrolled by the document mounts only the window's visible slice and updates on document scroll", () => {
    windowScrollY = 0;

    const count = 200;
    const items = Array.from({ length: count }, (_, index) => ({ key: `k${index}`, item: { Id: `k${index}` } }));
    const host = FakeElement.of("ui-items-view__host ui-scroll-y--auto", { "data-ui-items-host": "", "data-ui-host-mode": "virtualized" });
    const page = FakeElement.of("page").append(FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical", { "data-ui-id": "7" }).append(host));

    // Unbounded host: its own clientHeight equals its full 6,400 px content height, far taller than the 800 px phone window.
    host.rect = { left: 0, top: 120, width: 360, height: 6400 };
    Object.assign(host, { scrollHeight: 6400 });
    fakeDocument.body.replaceChildren(page);

    const engine = new ItemsVirtualizationEngine(real<ItemsVirtualizationEngineOptions>({
        root: real<ParentNode>(fakeDocument),
        metadata: { getItemValues: () => items, getItemsTemplateMetadata: () => undefined, getItemsFilterSortMetadata: () => undefined },
        templates: { getGroupTemplate: () => undefined, getEmptyTemplate: () => undefined },
        renderer: {
            getAncestorStack: () => [],
            renderItem: (_componentId: number, _item: unknown, key: string) => FakeElement.of("ui-items-view__item", { "data-ui-key": key }).append(new FakeInput())
        },
        state: {},
        dom: { invalidate: () => undefined }
    }));

    engine.sync(real<Element>(host));

    const mountedAtTop = host.children.filter(child => child.hasAttribute("data-ui-key"));

    assert.ok(mountedAtTop.length < 40, `expected only visible + overscan rows, got ${mountedAtTop.length}`);
    assert.equal(mountedAtTop[0].getAttribute("data-ui-key"), "k0");

    // Scroll the document 3,200 px down: the host's top stands at 120 - 3,200 = -3,080 px relative to the window.
    windowScrollY = 3200;
    host.rect = { left: 0, top: 120 - windowScrollY, width: 360, height: 6400 };
    fakeDocument.documentElement.dispatchEvent(new FakeEvent("scroll"));

    const mountedMidway = host.children.filter(child => child.hasAttribute("data-ui-key")).map(row => row.getAttribute("data-ui-key"));

    assert.equal(mountedMidway.includes("k0"), false);
    assert.equal(mountedMidway.includes("k100"), true);
    assert.ok(mountedMidway.length < 50);

    // Revealing a row scrolls the window itself rather than leaving scrollTop stuck on the unbounded host.
    engine.reveal(real<Element>(host), "k190", "end");
    assert.ok(windowScrollY > 5000);
});

test("an unbounded windowed list scrolled by the document asks for the next window as the phone viewport nears its edge", () => {
    windowScrollY = 0;

    const host = FakeElement.of("ui-items-view__host ui-scroll-y--auto", {
        "data-ui-items-host": "",
        "data-ui-host-mode": "windowed",
        "data-ui-window-size": "50",
        "data-ui-window-offset": "0",
        "data-ui-window-total": "200",
        "data-ui-window-more-after": "true"
    });

    for (let index = 0; index < 50; index++) {
        const row = FakeElement.of("ui-items-view__item", { "data-ui-key": `row-${index}` });

        row.rect = { left: 0, top: 100 + index * 40, width: 360, height: 40 };
        host.append(row);
    }

    host.rect = { left: 0, top: 100, width: 360, height: 8000 };
    Object.assign(host, { scrollHeight: 8000 });
    fakeDocument.body.replaceChildren(FakeElement.of("ui-items-view", { "data-ui-id": "9" }).append(host));

    const anchors: string[] = [];
    const engine = new ItemsWindowEngine({
        root: real<ParentNode>(fakeDocument),
        requestWindow: async request => {
            anchors.push(request.anchor);
        }
    });

    engine.start();
    assert.deepEqual(anchors, []);

    // Scroll the phone document to bring the tail of the 50-row window into view.
    windowScrollY = 1200;
    host.rect = { left: 0, top: 100 - windowScrollY, width: 360, height: 8000 };
    fakeDocument.documentElement.dispatchEvent(new FakeEvent("scroll"));

    assert.deepEqual(anchors, ["After"]);
});
