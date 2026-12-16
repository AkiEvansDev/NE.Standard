// A list popup on a phone is a sheet from the bottom: below the small breakpoint it takes no anchored place, stands in the top layer
// over a veil, keeps the keyboard and hides the page beside it from a screen reader until it closes; a list opened from one of its
// entries stands over it as a nested sheet, a row on top naming that entry leading back. From the small breakpoint up it is anchored
// as before. A swipe closes past a third of the sheet's height or on a flick.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

let phone = true;

installFakeDom({
    window: { addEventListener: () => undefined, removeEventListener: () => undefined, setTimeout, innerWidth: 390, innerHeight: 844 },
    MouseEvent: FakeEvent,
    // Asked of the small breakpoint (`min-width: 640px`), which a phone is under.
    matchMedia: () => ({ get matches() { return !phone; }, addEventListener: () => undefined }),
    getComputedStyle: () => ({ transform: "none", filter: "none", perspective: "none", direction: "ltr", transitionProperty: "all", transitionDuration: "0s", getPropertyValue: () => "" }),
    ResizeObserver: class {
        public observe(): void {
        }

        public unobserve(): void {
        }
    }
});

const { createPopups } = await import("../src/interactions/popup-service.ts");
const { hideAround } = await import("../src/interactions/popup-sheet.ts");
const { followSwipeDown, swipeCloses } = await import("../src/interactions/sheet-swipe.ts");

const popups = createPopups({ findEveryComponent: () => [] });

function scene(): { anchor: FakeElement; popup: FakeElement; page: FakeElement; entry: FakeElement; nested: FakeElement } {
    const anchor = new FakeElement("button");
    const entry = new FakeElement("button");
    const popup = new FakeElement().append(entry);
    const nested = new FakeElement();
    const page = new FakeElement("main").append(anchor);

    entry.textContent = "Open in";
    for (const child of [...fakeDocument.body.children])
        child.remove();
    fakeDocument.body.append(page, FakeElement.of("", { "data-ui-id": "1" }).append(popup, nested));

    return { anchor, popup, page, entry, nested };
}

const options = (reasons: string[] = []) => ({ placement: "bottom-start" as const, sheetOnPhone: true, closesOnTab: true, onDismiss: (reason: string) => reasons.push(reason) });

test("below the small breakpoint a list opened with sheetOnPhone is a sheet over a veil, its anchored place taken off", () => {
    phone = true;
    const { anchor, popup } = scene();

    popup.style.top = "120px";
    popup.style.left = "40px";

    const handle = popups.open(real(anchor), real(popup), options());

    assert.equal(popup.getAttribute("data-ui-sheet"), "root");
    assert.equal(popup.popoverOpen, true);
    assert.equal(popup.style.top, undefined);
    assert.equal(popup.style.left, undefined);

    const scrim = fakeDocument.body.querySelector(".ui-sheet-scrim");

    assert.equal(scrim?.popoverOpen, true);

    handle.close();

    assert.equal(popup.popoverOpen, false);
    assert.equal(scrim?.popoverOpen, false);
    assert.ok(popup.querySelector(".ui-sheet__handle") !== null, "handle stays mounted during exit slide");
});

test("from the small breakpoint up the same list stands beside its anchor", () => {
    phone = false;
    const { anchor, popup } = scene();

    anchor.rect = { left: 10, top: 10, width: 80, height: 30 };
    popup.rect = { left: 0, top: 0, width: 120, height: 60 };

    const handle = popups.open(real(anchor), real(popup), options());

    assert.equal(popup.hasAttribute("data-ui-sheet"), false);
    assert.equal(popup.style.top, "42px");

    handle.close();
    phone = true;
});

test("a sheet takes the keyboard and hides the page beside it from a screen reader until it closes", async () => {
    const { anchor, popup, page } = scene();

    anchor.focus();

    const handle = popups.open(real(anchor), real(popup), options());

    await Promise.resolve();

    assert.equal(fakeDocument.activeElement, popup);
    assert.equal(page.getAttribute("aria-hidden"), "true");

    handle.close();

    assert.equal(page.hasAttribute("aria-hidden"), false);
});

test("Escape closes a sheet as it closes a list beside its anchor, and gives the keyboard back to what opened it", async () => {
    const { anchor, popup, entry } = scene();
    const reasons: string[] = [];

    anchor.focus();
    popups.open(real(anchor), real(popup), options(reasons));
    await Promise.resolve();
    entry.focus();

    const key = new FakeKeyboardEvent("Escape", entry);

    fakeDocument.documentElement.dispatchEvent(key);

    assert.equal(key.defaultPrevented, true);
    assert.deepEqual(reasons, ["escape"]);
    assert.equal(popup.popoverOpen, false);
    assert.equal(fakeDocument.activeElement, anchor);
});

test("a list opened from a sheet's entry is a nested sheet, a row naming the entry on top, which leads back to the sheet", async () => {
    const { anchor, popup, entry, nested } = scene();
    const reasons: string[] = [];

    const outer = popups.open(real(anchor), real(popup), options());
    popups.open(real(entry), real(nested), { ...options(reasons), owner: real(entry) });
    await Promise.resolve();

    assert.equal(nested.getAttribute("data-ui-sheet"), "nested");
    assert.equal(popup.hasAttribute("data-ui-sheet-covered"), true);

    assert.equal(nested.children[0]?.classes.has("ui-sheet__handle"), true);

    const back = nested.children[1];

    assert.equal(back.classes.has("ui-sheet__back"), true);
    assert.equal(back.textContent, "Open in");
    assert.ok(back.children[0]?.classes.has("ui-icon-glyph--ne-arrow-back"), "the standard Back's glyph, which MapUIGlyph redraws by its class");

    back.click();

    assert.deepEqual(reasons, ["escape"]);
    assert.equal(nested.popoverOpen, false);
    assert.equal(popup.hasAttribute("data-ui-sheet-covered"), false);
    assert.equal(popup.popoverOpen, true);

    outer.close();
});

test("closing a sheet closes the nested one over it first", async () => {
    const { anchor, popup, entry, nested } = scene();
    const reasons: string[] = [];

    const outer = popups.open(real(anchor), real(popup), options());
    popups.open(real(entry), real(nested), { ...options(reasons), owner: real(entry) });
    await Promise.resolve();

    outer.close();

    assert.deepEqual(reasons, ["escape"]);
    assert.equal(nested.popoverOpen, false);
});

test("hiding the page beside a sheet leaves the sheet's own line and anything hidden already", () => {
    const sheet = new FakeElement();
    const sibling = new FakeElement();
    const hiddenAlready = FakeElement.of("", { "aria-hidden": "true" });
    const line = new FakeElement().append(sheet, sibling);
    const aside = new FakeElement();

    for (const child of [...fakeDocument.body.children])
        child.remove();
    fakeDocument.body.append(line, aside, hiddenAlready);

    const hidden = hideAround(real(sheet));

    assert.deepEqual(hidden, [sibling, aside]);
    assert.equal(line.hasAttribute("aria-hidden"), false);
    assert.equal(sheet.hasAttribute("aria-hidden"), false);
});

test("a swipe closes past a third of the sheet's height or on a flick, and springs back short of both", () => {
    assert.equal(swipeCloses(140, 400, 0.1), true);
    assert.equal(swipeCloses(120, 400, 0.1), false);
    assert.equal(swipeCloses(40, 400, 0.9), true);
    assert.equal(swipeCloses(4, 400, 0.9), false);
});

test("handleOnly restricts a touch swipe-down to the top handle band so drags inside a picker stay its own", () => {
    const sheet = new FakeElement();
    sheet.rect = { left: 0, top: 200, width: 390, height: 300 };
    let closed = 0;

    const pointer = (type: string, y: number, timeStamp: number): FakeEvent => Object.assign(new FakeEvent(type), {
        isPrimary: true,
        button: 0,
        pointerId: 1,
        pointerType: "touch",
        clientX: 100,
        clientY: y,
        timeStamp
    });

    const detach = followSwipeDown(real(sheet), real(sheet), () => closed++, true);

    // Touch drag starting 80 px below top (inside HSV square / clock wheel) does not drag the sheet.
    sheet.dispatchEvent(pointer("pointerdown", 280, 0));
    sheet.dispatchEvent(pointer("pointermove", 450, 50));
    sheet.dispatchEvent(pointer("pointerup", 450, 100));
    assert.equal(closed, 0);
    assert.equal(sheet.style["--ui-sheet-drag"], undefined);

    // Touch drag starting 12 px below top (inside the 24 px handle band) drags and closes the sheet.
    sheet.dispatchEvent(pointer("pointerdown", 212, 200));
    sheet.dispatchEvent(pointer("pointermove", 340, 260));
    sheet.dispatchEvent(pointer("pointerup", 340, 320));
    assert.equal(closed, 1);

    detach();
});

test("a sheet swipes down from its handle band or pinned header while keeping the scrolling options list free for compositor touch scroll", () => {
    const header = FakeElement.of("ui-search__head");
    const list = FakeElement.of("ui-select__list");
    const option = FakeElement.of("ui-select__option");
    const sheet = new FakeElement().append(header, list.append(option));
    sheet.rect = { left: 0, top: 200, width: 390, height: 300 };
    list.scrollTop = 64;
    let closed = 0;

    const pointer = (type: string, y: number, timeStamp: number): FakeEvent => Object.assign(new FakeEvent(type), {
        isPrimary: true,
        button: 0,
        pointerId: 1,
        pointerType: "touch",
        clientX: 100,
        clientY: y,
        timeStamp
    });

    const detach = followSwipeDown(real(sheet), real(list), () => closed++);
    const handle = sheet.querySelector(".ui-sheet__handle");

    assert.ok(handle !== null, "the dedicated handle hit-band is mounted at the top of the sheet");

    // Dragging down on an option inside the list never intercepts native compositor touch scrolling, even at scrollTop 0.
    option.dispatchEvent(pointer("pointerdown", 300, 0));
    sheet.dispatchEvent(pointer("pointermove", 450, 50));
    sheet.dispatchEvent(pointer("pointerup", 450, 100));
    assert.equal(closed, 0);

    list.scrollTop = 0;
    option.dispatchEvent(pointer("pointerdown", 300, 120));
    sheet.dispatchEvent(pointer("pointermove", 450, 170));
    sheet.dispatchEvent(pointer("pointerup", 450, 220));
    assert.equal(closed, 0);

    // Dragging down from the pinned search header above the list closes the sheet even when the list was scrolled.
    list.scrollTop = 64;
    header.dispatchEvent(pointer("pointerdown", 240, 250));
    sheet.dispatchEvent(pointer("pointermove", 390, 300));
    sheet.dispatchEvent(pointer("pointerup", 390, 350));
    assert.equal(closed, 1);

    // Dragging down from the dedicated `.ui-sheet__handle` hit-band also closes the sheet.
    handle.dispatchEvent(pointer("pointerdown", 230, 400));
    sheet.dispatchEvent(pointer("pointermove", 390, 450));
    sheet.dispatchEvent(pointer("pointerup", 390, 500));
    assert.equal(closed, 2);

    detach();
    assert.equal(sheet.querySelector(".ui-sheet__handle"), null);

    const detachKept = followSwipeDown(real(sheet), real(list), () => closed++, false, true);

    assert.ok(sheet.querySelector(".ui-sheet__handle") !== null);
    detachKept();
    assert.ok(sheet.querySelector(".ui-sheet__handle") !== null, "keepHandle leaves the handle band intact throughout the sheet's exit slide");
});

test("Search opens as a phone sheet while free-text MultiSelect stays anchored, menu Flyouts open as sheets, and scrim clicks leave underlying Flyouts open", async () => {
    phone = true;
    const { SelectInteractionEngine } = await import("../src/interactions/select-interaction-engine.ts");
    const { FlyoutInteractionEngine } = await import("../src/interactions/flyout-interaction-engine.ts");
    const { FakeInput } = await import("./fake-dom.ts");

    const host = new FakeElement("div");
    for (const child of [...fakeDocument.body.children])
        child.remove();
    fakeDocument.body.append(host);

    // 1. SearchComponent -> opens as bottom sheet on phone.
    const searchInput = Object.assign(new FakeInput("search"), { className: "ui-search__input ui-field" });
    const searchTrigger = FakeElement.of("ui-select__trigger", {}, "button");
    const searchList = FakeElement.of("ui-select__list", { role: "listbox" }).append(FakeElement.of("ui-select__option", { role: "option", "data-ui-key": "a" }));
    const searchPopup = FakeElement.of("ui-select__popup").append(FakeElement.of("ui-search__head").append(FakeElement.of("ui-search__field").append(searchInput)), searchList);
    const search = FakeElement.of("ui-search ui-select", { "data-ui-id": "10" }).append(searchTrigger, FakeElement.of("ui-select__value", { type: "hidden" }, "input"), searchPopup);

    // 2. Free-text MultiSelectComponent -> stays anchored (inline entry sits in the trigger on the page).
    const freeEntry = Object.assign(new FakeInput("text"), { className: "ui-multi-select__entry", value: "al" });
    const freeTrigger = FakeElement.of("ui-select__trigger").append(FakeElement.of("ui-multi-select__chips").append(freeEntry));
    const freeOption = FakeElement.of("ui-select__option", { role: "option", "data-ui-key": "alpha" });
    freeOption.textContent = "Alpha";
    const freePopup = FakeElement.of("ui-select__popup ui-select__list", { role: "listbox" }).append(freeOption);
    const freeMulti = FakeElement.of("ui-multi-select ui-select", { "data-ui-id": "11", "data-ui-select-free-text": "" }).append(freeTrigger, freePopup);
    freeTrigger.rect = { left: 10, top: 40, width: 200, height: 32 };
    freePopup.rect = { left: 0, top: 0, width: 200, height: 80 };

    // 3. Menu Flyout -> opens as bottom sheet on phone; Panel Flyout -> stays anchored, and tapping scrim of a Select inside it closes only the Select sheet.
    const menuAnchorBtn = FakeElement.of("ui-button", {}, "button");
    const menuFlyoutContent = FakeElement.of("ui-flyout__content", { role: "dialog", tabindex: "-1" }).append(FakeElement.of("ui-menu"));
    const menuFlyout = FakeElement.of("ui-flyout", { "data-ui-id": "12" }).append(FakeElement.of("ui-flyout__anchor").append(menuAnchorBtn), menuFlyoutContent);

    const innerSelectTrigger = FakeElement.of("ui-select__trigger", {}, "button");
    const innerSelectPopup = FakeElement.of("ui-select__popup ui-select__list", { role: "listbox" }).append(FakeElement.of("ui-select__option", { role: "option", "data-ui-key": "x" }));
    const innerSelect = FakeElement.of("ui-select", { "data-ui-id": "14" }).append(innerSelectTrigger, FakeElement.of("ui-select__value", { type: "hidden" }, "input"), innerSelectPopup);
    const panelAnchorBtn = FakeElement.of("ui-button", {}, "button");
    const panelContent = FakeElement.of("ui-flyout__content", { role: "dialog", tabindex: "-1" }).append(FakeElement.of("ui-container").append(innerSelect));
    const panelFlyout = FakeElement.of("ui-flyout", { "data-ui-id": "13" }).append(FakeElement.of("ui-flyout__anchor").append(panelAnchorBtn), panelContent);
    panelAnchorBtn.rect = { left: 10, top: 100, width: 100, height: 32 };
    panelContent.rect = { left: 0, top: 0, width: 220, height: 120 };

    host.append(search, freeMulti, menuFlyout, panelFlyout);

    new SelectInteractionEngine({ root: real<ParentNode>(host) });
    const flyoutEngine = new FlyoutInteractionEngine({ root: real<ParentNode>(host) });

    searchTrigger.click();
    assert.equal(searchPopup.getAttribute("data-ui-sheet"), "root");
    assert.equal(searchPopup.popoverOpen, true);
    searchTrigger.click();
    assert.equal(searchPopup.popoverOpen, false);

    freeEntry.dispatchEvent(new FakeKeyboardEvent("ArrowDown", freeEntry));
    assert.equal(freeMulti.classes.has("ui-select--open"), true);
    assert.equal(freePopup.hasAttribute("data-ui-sheet"), false);
    fakeDocument.documentElement.dispatchEvent(new FakeKeyboardEvent("Escape", freeEntry));

    menuAnchorBtn.click();
    assert.equal(menuFlyoutContent.getAttribute("data-ui-sheet"), "root");
    assert.equal(menuFlyoutContent.popoverOpen, true);
    menuAnchorBtn.click();

    panelAnchorBtn.click();
    assert.equal(panelFlyout.classes.has("ui-flyout--open"), true);
    assert.equal(panelContent.hasAttribute("data-ui-sheet"), false);

    innerSelectTrigger.click();
    assert.equal(innerSelect.classes.has("ui-select--open"), true);
    assert.equal(innerSelectPopup.getAttribute("data-ui-sheet"), "root");

    const scrim = fakeDocument.body.querySelector(".ui-sheet-scrim")!;
    const scrimPath = (): unknown[] => [scrim, fakeDocument.body, fakeDocument.documentElement];
    fakeDocument.documentElement.dispatchEvent(Object.assign(new FakeEvent("pointerdown"), { target: scrim, button: 0, composedPath: scrimPath }));
    fakeDocument.documentElement.dispatchEvent(Object.assign(new FakeEvent("click"), { target: scrim, button: 0, composedPath: scrimPath }));

    assert.equal(innerSelect.classes.has("ui-select--open"), false, "scrim click dismisses the child Select sheet");
    assert.equal(panelFlyout.classes.has("ui-flyout--open"), true, "scrim click preserves the underlying anchored Flyout");

    panelAnchorBtn.click();
    flyoutEngine.dispose();
});
