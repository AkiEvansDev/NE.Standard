// An end-anchored list that stood at its end stays there while a row grows after its first paint (a picture loading), until the reader
// scrolls away; one the reader scrolled up keeps the row being read in place while rows above it grow. Rows are watched by their boxes,
// since growing touches no node and no text, and so is the list's own box, whose padding (what stands over its end) moves the end. The end is the whole way down, with a step of room the stylesheet keeps past the last row.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

import { FakeElement, FakeEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

type Entry = { readonly target: FakeElement };

let notify: ((entries: readonly Entry[]) => void) | null = null;
const observed = new Set<FakeElement>();

installFakeDom({
    MutationObserver: class {
        public observe(): void {
        }

        public disconnect(): void {
        }
    },
    ResizeObserver: class {
        public constructor(callback: (entries: readonly Entry[]) => void) {
            notify = callback;
        }

        public observe(target: FakeElement): void {
            observed.add(target);
        }

        public unobserve(target: FakeElement): void {
            observed.delete(target);
        }
    },
    getComputedStyle: () => ({ overflowAnchor: "none" })
});

const { ScrollAnchorEngine, holdAtEnd } = await import("../src/interactions/scroll-anchor-engine.ts");

/** A windowed feed anchored to its end: 300 tall, its rows laid out from `top` as a test places them. */
function feed(scrollTop: number, ...rows: FakeElement[]): FakeElement {
    const host = FakeElement.of("ui-items-view__host", { "data-ui-scroll-anchor": "End", "data-ui-host-mode": "windowed" });

    host.rect = { left: 0, top: 0, width: 400, height: 300 };
    host.scrollTop = scrollTop;
    Object.assign(host, { scrollHeight: 1000 });
    fakeDocument.body.replaceChildren(host.append(FakeElement.of("", { "data-ui-window-spacer": "top" }), ...rows));

    return host;
}

function rowAt(key: string, top: number, height: number): FakeElement {
    const row = FakeElement.of("ui-items-view__item", { "data-ui-key": key });

    row.rect = { left: 0, top, width: 400, height };

    return row;
}

/** The observer's word on the rows, as the browser gives it after layout. */
function resized(...rows: FakeElement[]): void {
    notify?.(rows.map(target => ({ target })));
}

function grow(row: FakeElement, height: number, host: FakeElement): void {
    Object.assign(host, { scrollHeight: (host as unknown as { scrollHeight: number }).scrollHeight + height - row.rect.height });
    row.rect = { ...row.rect, height };
}

test("a list standing at its end follows a row that grows after its first paint", () => {
    const photo = rowAt("m3", 200, 100);
    const host = feed(700, rowAt("m1", 0, 100), rowAt("m2", 100, 100), photo);

    new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });
    resized(...host.children.slice(1));

    // The spacer is the engines' to size; only the rows are watched.
    assert.equal(observed.has(host.children[0]), false);
    assert.equal(observed.has(photo), true);

    grow(photo, 434, host);
    resized(photo);

    assert.equal(host.scrollTop, 1334);
});

test("a list standing at its end stays there as its own box changes: a padding grown inside the scroll moves the end", () => {
    const host = feed(700, rowAt("m1", 0, 100));

    new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });

    assert.equal(observed.has(host), true);

    Object.assign(host, { scrollHeight: 1152 });
    resized(host);

    assert.equal(host.scrollTop, 1152);
});

test("a list stopped inside the end's slack is taken the whole way, so its last row is not a few pixels short", () => {
    const host = feed(698, rowAt("m1", 0, 100));

    new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });

    assert.equal(host.scrollTop, 1000);
});

test("a row that grew between the list's scroll to its end and its first sight is followed", () => {
    const photo = rowAt("m1", 0, 100);
    const host = feed(700, photo);

    new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });

    grow(photo, 434, host);
    resized(photo);

    assert.equal(host.scrollTop, 1334);
});

test("an end-anchored list keeps a step of room past its last row, where a raised row's shadow stands", async () => {
    const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
    const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

    // Unless the view has a Padding of its own, which says where its end stands.
    assert.match(css, /\n\.ui-items-view > \[data-ui-scroll-anchor="End"\]:not\(\[data-ui-has-items-padding\]\) \{\s*padding-block-end: 0\.25rem;\s*\}/);
});

test("a list the reader scrolled up keeps the row they read in place while a row above it grows, and one below moves nothing", () => {
    const above = rowAt("m1", -200, 100);
    const below = rowAt("m9", 250, 100);
    const host = feed(100, above, rowAt("m2", 0, 100), below);

    new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });

    // The reader scrolls up from the end the list opened at.
    host.scrollTop = 100;
    host.dispatchEvent(new FakeEvent("scroll"));
    resized(above, below);

    grow(above, 150, host);
    grow(below, 400, host);
    resized(above, below);

    assert.equal(host.scrollTop, 150);
});

test("a jump to the end stands there through an older window and what grows, until the reader scrolls", () => {
    const row = rowAt("m1", 0, 100);
    const host = feed(700, row);

    new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });
    resized(row);

    // The jump lands where the window it reads there is not laid out yet: the host still holds an older window, short of its end.
    host.setAttribute("data-ui-window-more-after", "true");
    holdAtEnd(real<Element>(host));
    host.scrollTop = 400;
    host.dispatchEvent(new FakeEvent("scroll"));

    grow(row, 300, host);
    resized(row);
    assert.equal(host.scrollTop, 1200);

    // The reader's own wheel lets go: what grows after moves nothing.
    row.dispatchEvent(new FakeEvent("wheel"));
    host.scrollTop = 500;
    host.dispatchEvent(new FakeEvent("scroll"));
    grow(row, 400, host);
    resized(row);
    assert.equal(host.scrollTop, 500);
});

test("a row taken off the page is no longer watched", () => {
    const row = rowAt("m1", 0, 100);

    feed(700, row);
    new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });
    assert.equal(observed.has(row), true);

    row.remove();
    resized(row);

    assert.equal(observed.has(row), false);
});

test("without the observer the engine still follows what is added", () => {
    const saved = globalThis.ResizeObserver;

    Reflect.deleteProperty(globalThis, "ResizeObserver");

    try {
        const host = feed(0, rowAt("m1", 0, 100));

        new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });

        assert.equal(host.scrollTop, 1000);
    }
    finally {
        globalThis.ResizeObserver = saved;
    }
});

test("an end-anchored list the reader scrolled up re-pins to its end when emptied and refilled", () => {
    let followMutated = null as ((containers: Iterable<FakeElement>) => void) | null;
    const saved = globalThis.MutationObserver;

    globalThis.MutationObserver = class {
        public constructor(callback: (records: readonly { readonly type: string; readonly target: FakeElement; readonly addedNodes: readonly FakeElement[]; readonly removedNodes: readonly FakeElement[] }[]) => void) {
            followMutated = containers => {
                callback([...containers].map(target => ({ type: "childList", target, addedNodes: [], removedNodes: [] })));
            };
        }

        public observe(): void {
        }

        public disconnect(): void {
        }
    } as unknown as typeof MutationObserver;

    try {
        const host = feed(100, rowAt("m1", 0, 100), rowAt("m2", 100, 100));

        new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });

        // Reader scrolled up from the end.
        host.scrollTop = 100;
        host.dispatchEvent(new FakeEvent("scroll"));

        // Invalidate() empties the rows, then new rows arrive.
        host.replaceChildren(FakeElement.of("", { "data-ui-window-spacer": "top" }));
        followMutated?.([host]);

        host.append(rowAt("m3", 0, 100), rowAt("m4", 100, 100));
        Object.assign(host, { scrollHeight: 1200 });
        followMutated?.([host]);

        assert.equal(host.scrollTop, 1200);
    }
    finally {
        globalThis.MutationObserver = saved;
    }
});

test("streamed character mutations inside an already-measured row skip synchronous scrollHeight reads until ResizeObserver reports growth", () => {
    let mutate = null as ((records: readonly { readonly type: string; readonly target: FakeElement; readonly addedNodes?: readonly FakeElement[]; readonly removedNodes?: readonly FakeElement[] }[]) => void) | null;
    const saved = globalThis.MutationObserver;

    globalThis.MutationObserver = class {
        public constructor(callback: typeof mutate) {
            mutate = callback;
        }

        public observe(): void {
        }

        public disconnect(): void {
        }
    } as unknown as typeof MutationObserver;

    try {
        const span = FakeElement.of("token");
        const reply = rowAt("m2", 100, 100).append(span);
        const host = feed(700, rowAt("m1", 0, 100), reply);

        new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });
        resized(...host.children.slice(1));

        let scrollHeightReads = 0;
        let currentScrollHeight = 1000;

        Object.defineProperty(host, "scrollHeight", {
            configurable: true,
            get(): number {
                scrollHeightReads++;
                return currentScrollHeight;
            },
            set(next: number): void {
                currentScrollHeight = next;
            }
        });

        // Streaming tokens inside `span` without line wrap must not read `host.scrollHeight`.
        mutate?.([{ type: "characterData", target: span }]);
        mutate?.([{ type: "childList", target: span, addedNodes: [FakeElement.of("code")], removedNodes: [] }]);
        assert.equal(scrollHeightReads, 0);

        // Once layout actually wraps a line, ResizeObserver scrolls to the new end.
        currentScrollHeight = 1020;
        reply.rect = { ...reply.rect, height: 120 };
        resized(reply);
        assert.equal(host.scrollTop, 1020);
    }
    finally {
        globalThis.MutationObserver = saved;
    }
});

test("an end-anchored list with EndReserve starts at zero on mount, absorbs streamed tail growth without moving scrollTop, and keeps leftover room on short replies", () => {
    let mutate = null as ((records: readonly { readonly type: string; readonly target: FakeElement; readonly addedNodes?: readonly FakeElement[]; readonly removedNodes?: readonly FakeElement[] }[]) => void) | null;
    const saved = globalThis.MutationObserver;

    globalThis.MutationObserver = class {
        public constructor(callback: typeof mutate) {
            mutate = callback;
        }

        public observe(): void {
        }

        public disconnect(): void {
        }
    } as unknown as typeof MutationObserver;

    try {
        const m1 = rowAt("m1", 0, 100);
        const m2 = rowAt("m2", 100, 100);
        const host = feed(700, m1, m2);

        host.setAttribute("style", "--ui-items-view-end-reserve: 200px;");
        host.style["--ui-items-view-end-reserve"] = "200px";

        let contentHeight = 1000;

        Object.defineProperty(host, "scrollHeight", {
            configurable: true,
            get(): number {
                const reserve = Number.parseFloat(String(host.style["--ui-scroll-end-reserve"] ?? "")) || 0;
                return contentHeight + reserve;
            }
        });

        new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });
        resized(m1, m2);

        // Opening an existing conversation arms no empty hole beneath finished messages.
        assert.equal(host.style["--ui-scroll-end-reserve"], undefined);
        assert.equal(host.scrollTop, 1000);

        // Appending user + assistant rows arms the 200px reserve once and scrolls to the new end (1100 + 200 = 1300).
        const user = rowAt("m3", 200, 60);
        const reply = rowAt("m4", 260, 40);

        host.append(user, reply);
        contentHeight = 1100;
        mutate?.([{ type: "childList", target: host, addedNodes: [user, reply], removedNodes: [] }]);
        resized(user, reply);

        assert.equal(host.style["--ui-scroll-end-reserve"], "200px");
        assert.equal(host.scrollTop, 1300);

        // Streamed lines (+80px, then +60px) shrink the reserve (200 -> 120 -> 60) while scrollHeight (1300) and scrollTop stay frozen.
        contentHeight += 80;
        reply.rect = { ...reply.rect, height: 120 };
        resized(reply);
        assert.equal(host.style["--ui-scroll-end-reserve"], "120px");
        assert.equal(host.scrollTop, 1300);

        contentHeight += 60;
        reply.rect = { ...reply.rect, height: 180 };
        resized(reply);
        assert.equal(host.style["--ui-scroll-end-reserve"], "60px");
        assert.equal(host.scrollTop, 1300);

        // Exceeding the remaining 60px (+100px -> net +40px) consumes the rest of the reserve and advances scrollTop to 1340.
        contentHeight += 100;
        reply.rect = { ...reply.rect, height: 280 };
        resized(reply);
        assert.equal(host.style["--ui-scroll-end-reserve"], undefined);
        assert.equal(host.scrollTop, 1340);
    }
    finally {
        globalThis.MutationObserver = saved;
    }
});

test("a smooth end-anchored list opens immediately on mount, glides across animation frames on growth, and yields to an upward reader scroll", () => {
    const frames: ((now: number) => void)[] = [];
    const savedRaf = globalThis.requestAnimationFrame;
    const savedCancel = globalThis.cancelAnimationFrame;

    globalThis.requestAnimationFrame = (callback: (now: number) => void): number => {
        frames.push(callback);
        return frames.length;
    };
    globalThis.cancelAnimationFrame = (): void => {
        frames.length = 0;
    };

    try {
        const reply = rowAt("m1", 0, 100);
        const host = feed(500, reply);

        host.setAttribute("data-ui-scroll-anchor-smooth", "");

        new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });
        resized(reply);

        // Initial mount snaps straight to the end without animating through history.
        assert.equal(host.scrollTop, 1000);
        assert.equal(frames.length, 0);

        // Simulate realistic browser clamping (max scrollTop = scrollHeight - clientHeight = 700), then grow by +100px (target = 800).
        host.scrollTop = 700;
        grow(reply, 200, host);
        resized(reply);

        assert.equal(frames.length, 1);
        assert.equal(host.scrollTop, 700);

        // Step two frames: scrollTop advances smoothly and intermediate scroll events do not unpin the container.
        let now = 16;
        const firstStep = frames.shift();
        firstStep?.(now);
        host.dispatchEvent(new FakeEvent("scroll"));
        assert.ok(host.scrollTop > 700 && host.scrollTop < 800, `expected intermediate glide, got ${host.scrollTop}`);

        // Reader pulls upward mid-glide: chase cancels immediately and subsequent growth leaves scrollTop where the reader put it.
        host.scrollTop -= 20;
        host.dispatchEvent(new FakeEvent("scroll"));

        while (frames.length > 0) {
            now += 16;
            frames.shift()?.(now);
        }

        const readerTop = host.scrollTop;
        grow(reply, 260, host);
        resized(reply);
        assert.equal(host.scrollTop, readerTop);
    }
    finally {
        globalThis.requestAnimationFrame = savedRaf;
        globalThis.cancelAnimationFrame = savedCancel;
    }
});

test("a smooth end-anchored list whose own box shrinks under a growing composer stays at its end at once, gliding nothing", () => {
    const frames: ((now: number) => void)[] = [];
    const savedRaf = globalThis.requestAnimationFrame;

    globalThis.requestAnimationFrame = (callback: (now: number) => void): number => {
        frames.push(callback);
        return frames.length;
    };

    try {
        const host = feed(700, rowAt("m1", 0, 100));

        host.setAttribute("data-ui-scroll-anchor-smooth", "");
        new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });
        assert.equal(host.scrollTop, 1000);

        // The composer below grew a line: the list's box is 20 shorter, its content as it was, so its end moved by the box alone.
        host.rect = { ...host.rect, height: 280 };
        host.scrollTop = 980;
        resized(host);

        assert.equal(host.scrollTop, 1000);
        assert.equal(frames.length, 0);
    }
    finally {
        globalThis.requestAnimationFrame = savedRaf;
    }
});

test("shrinking the last row (closing an inline editor or fold) never re-arms EndReserve, while BindEndReserve arms in-place streams and clears on finish", () => {
    let patchListener = null as ((change: { readonly components: readonly Element[] }) => void) | null;
    const propertyPatchEngine = {
        addValueChangeHandler(handler: (change: { readonly components: readonly Element[] }) => void): () => void {
            patchListener = handler;
            return () => {
                patchListener = null;
            };
        }
    };

    const m1 = rowAt("m1", 0, 100);
    const last = rowAt("m2", 100, 436);
    const host = feed(700, m1, last);
    const wrapper = FakeElement.of("ui-items-view");

    fakeDocument.body.replaceChildren(wrapper.append(host));
    host.setAttribute("style", "--ui-items-view-end-reserve: 200px;");
    host.style["--ui-items-view-end-reserve"] = "200px";

    let contentHeight = 1136;

    Object.defineProperty(host, "scrollHeight", {
        configurable: true,
        get(): number {
            const reserve = Number.parseFloat(String(host.style["--ui-scroll-end-reserve"] ?? "")) || 0;
            return contentHeight + reserve;
        }
    });

    new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body), propertyPatchEngine });
    resized(m1, last);
    assert.equal(host.style["--ui-scroll-end-reserve"], undefined);

    // Closing an inline editor shrinks the last message by 38px (436 -> 398): no reserve hole must open below it.
    contentHeight = 1098;
    last.rect = { ...last.rect, height: 398 };
    resized(last);
    assert.equal(host.style["--ui-scroll-end-reserve"], undefined);

    // Dynamic BindEndReserve: idle (0) -> streaming in-place regenerate (200) -> finished short reply (0).
    host.setAttribute("style", "");
    delete host.style["--ui-items-view-end-reserve"];
    patchListener?.({ components: [real<Element>(wrapper)] });

    contentHeight = 760;
    last.rect = { ...last.rect, height: 60 };
    host.setAttribute("style", "--ui-items-view-end-reserve: 200px;");
    host.style["--ui-items-view-end-reserve"] = "200px";
    patchListener?.({ components: [real<Element>(wrapper)] });
    resized(last);
    assert.equal(host.style["--ui-scroll-end-reserve"], "200px");
    assert.equal(host.scrollTop, 960);

    // Stream finishes after +80px (120px reserve still left): binding EndReserve back to 0 clears the leftover room immediately.
    contentHeight = 840;
    last.rect = { ...last.rect, height: 140 };
    resized(last);
    assert.equal(host.style["--ui-scroll-end-reserve"], "120px");

    host.setAttribute("style", "");
    delete host.style["--ui-items-view-end-reserve"];
    patchListener?.({ components: [real<Element>(wrapper)] });
    assert.equal(host.style["--ui-scroll-end-reserve"], undefined);
});

test("a transient composer collapse during text replacement clamps scrollTop without unpinning the feed on the late scroll event", () => {
    const frames: ((now: number) => void)[] = [];
    const savedRaf = globalThis.requestAnimationFrame;

    globalThis.requestAnimationFrame = (callback: (now: number) => void): number => {
        frames.push(callback);
        return frames.length;
    };

    try {
        const reply = rowAt("m1", 0, 100);
        const host = feed(700, reply);
        const composer = FakeElement.of("ui-text-area__field", {}, "textarea");

        Object.defineProperty(host, "clientHeight", { configurable: true, get: () => host.rect.height });
        fakeDocument.body.replaceChildren(host, composer);

        new ScrollAnchorEngine({ root: real<ParentNode>(fakeDocument.body) });
        resized(reply);

        // Browser clamped max scrollTop = 1000 - 300 = 700.
        host.scrollTop = 700;

        // Replacing multi-line text fires input, clamps scrollTop to 600 while composer collapses, then restores clientHeight=300 before scroll fires.
        composer.dispatchEvent(new FakeEvent("beforeinput"));
        host.scrollTop = 600;
        composer.dispatchEvent(new FakeEvent("input"));
        host.dispatchEvent(new FakeEvent("scroll"));

        // Feed stays pinned and restores scrollTop to the end instead of detaching 100px short.
        assert.equal(host.scrollTop, 1000);

        while (frames.length > 0)
            frames.shift()?.(16);

        // Once the edit frame settles, an ordinary scroll upward still unpins the feed.
        host.scrollTop = 500;
        host.dispatchEvent(new FakeEvent("scroll"));
        grow(reply, 200, host);
        resized(reply);
        assert.equal(host.scrollTop, 500);
    }
    finally {
        globalThis.requestAnimationFrame = savedRaf;
    }
});
