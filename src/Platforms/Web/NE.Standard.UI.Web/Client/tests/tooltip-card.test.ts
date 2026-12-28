// Card tooltips (`TooltipTitle`, `TooltipImage`) and composite row template stamping: switches `.ui-tooltip` into `.ui-tooltip--card`
// with a 64 × 64 px image, plain-text heading, and inline-markup body, rejects unsafe image URLs, and returns to plain text layout
// when hovering an ordinary anchor.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, FakeEvent, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, clearTimeout, innerWidth: 1024, innerHeight: 768 },
    getComputedStyle: () => ({ getPropertyValue: () => "", transform: "none", filter: "none", perspective: "none", position: "static", overflowX: "visible", overflowY: "visible" }),
    ResizeObserver: class {
        public observe(): void {
        }

        public unobserve(): void {
        }
    }
});

const { startTooltips } = await import("../src/interactions/tooltip-engine.ts");
const { noteKey } = await import("../src/interactions/popup-focus.ts");
const { renderCompositeItem } = await import("../src/items/items-composite-renderer.ts");
const { DomOperationRegistry } = await import("../src/updates/dom-operation-registry.ts");

startTooltips();

function focusByKey(control: FakeElement): FakeElement {
    noteKey(real<Event>(new FakeKeyboardEvent("Tab")));
    control.focus();

    const domEvent = new FakeEvent("focusin");

    domEvent.target = control;
    fakeDocument.documentElement.dispatchEvent(domEvent);

    const tooltip = fakeDocument.body.querySelector(".ui-tooltip");

    assert.ok(tooltip !== null);

    return tooltip;
}

test("card tooltip renders 64x64 image, plain-text title, and inline-markup body, then reverts for plain tooltips", () => {
    const cardRow = FakeElement.of("ui-table__row", {
        tabindex: "0",
        "data-ui-tooltip-title": "Ferrium [Ore](https://ignored.example)",
        "data-ui-tooltip-image": "/images/ferrium.png",
        "data-ui-tooltip": "Smelted into **Ferrium Ingot**."
    });
    const plainButton = FakeElement.of("ui-button", {
        tabindex: "0",
        "data-ui-tooltip": "Save changes"
    }, "button");

    fakeDocument.body.append(cardRow, plainButton);

    const tooltip = focusByKey(cardRow);

    assert.equal(tooltip.classes.has("ui-tooltip--card"), true);
    assert.equal(tooltip.classes.has("ui-tooltip--visible"), true);

    const image = tooltip.querySelector(".ui-tooltip__image");
    const title = tooltip.querySelector(".ui-tooltip__title");
    const body = tooltip.querySelector(".ui-tooltip__body");

    assert.notEqual(image, null);
    assert.equal(image?.getAttribute("src"), "/images/ferrium.png");
    assert.equal(title?.textContent, "Ferrium [Ore](https://ignored.example)");
    assert.equal(title?.querySelector("a"), null);
    assert.equal(body?.textContent, "Smelted into Ferrium Ingot.");
    assert.notEqual(body?.querySelector("strong"), null);
    assert.equal(tooltip.getAttribute("data-ui-tooltip-text"), "Ferrium [Ore](https://ignored.example)\nSmelted into Ferrium Ingot.");

    focusByKey(plainButton);

    assert.equal(tooltip.classes.has("ui-tooltip--card"), false);
    assert.equal(tooltip.querySelector(".ui-tooltip__image"), null);
    assert.equal(tooltip.textContent, "Save changes");
});

test("card tooltip opens when only TooltipTitle or safe TooltipImage is set, and ignores unsafe javascript image URLs", () => {
    const titleOnly = FakeElement.of("ui-button", {
        tabindex: "0",
        "data-ui-tooltip-title": "Originium Powder"
    }, "button");
    const unsafeImageOnly = FakeElement.of("ui-button", {
        tabindex: "0",
        "data-ui-tooltip-image": "javascript:alert(1)"
    }, "button");

    fakeDocument.body.append(titleOnly, unsafeImageOnly);

    const tooltip = focusByKey(titleOnly);

    assert.equal(tooltip.classes.has("ui-tooltip--card"), true);
    assert.equal(tooltip.querySelector(".ui-tooltip__image"), null);
    assert.equal(tooltip.querySelector(".ui-tooltip__title")?.textContent, "Originium Powder");

    const focusOut = new FakeEvent("focusout");
    focusOut.target = titleOnly;
    fakeDocument.documentElement.dispatchEvent(focusOut);
    assert.equal(tooltip.classes.has("ui-tooltip--visible"), false);

    focusByKey(unsafeImageOnly);
    assert.equal(tooltip.classes.has("ui-tooltip--visible"), false);
});

test("composite row stamping copies static and bound tooltip attributes from DefaultRowTemplate onto client-built rows", () => {
    const rowTemplateElement = FakeElement.of("ui-container", {
        "data-ui-id": "42",
        "data-ui-context-menu-owner": "",
        "data-ui-context-menu-later": "",
        "data-ui-action-bar": "end",
        "data-ui-tooltip-image-placement": "top",
        "data-ui-tooltip-placement": "right",
        "data-ui-bind-tooltip-title": "1"
    });
    const attributeEntries = [...rowTemplateElement.attributes.entries()].map(([name, value]) => ({ name, value }));
    Object.assign(rowTemplateElement.attributes, { [Symbol.iterator]: () => attributeEntries[Symbol.iterator]() });
    const templateWrapper = Object.assign(FakeElement.of("", {}, "template"), {
        content: { firstElementChild: rowTemplateElement }
    });
    let populatedId = 0;

    const rendered = renderCompositeItem(
        {
            itemElementName: "div",
            itemClassName: "ui-table__row",
            itemRole: "row",
            hostSlotVariantKey: "row",
            slots: []
        },
        10,
        { Id: "r1" },
        "r1",
        [],
        {
            getVariantTemplate: (_id: number, key: string) => key === "row" ? real<HTMLTemplateElement>(templateWrapper) : undefined
        } as never,
        {
            populateElement: (element: Element, _item: unknown, scopeId: number) => {
                populatedId = scopeId;
                element.setAttribute("data-ui-tooltip-title", "Bound Row Card");
            },
            renderFromTemplate: () => null,
            registerItemScope: () => undefined
        } as never
    );

    assert.notEqual(rendered, null);
    assert.equal(populatedId, 42);
    assert.equal(rendered?.hasAttribute("data-ui-context-menu-owner"), true);
    assert.equal(rendered?.hasAttribute("data-ui-context-menu-later"), true);
    assert.equal(rendered?.getAttribute("data-ui-action-bar"), "end");
    assert.equal(rendered?.getAttribute("data-ui-tooltip-image-placement"), "top");
    assert.equal(rendered?.getAttribute("data-ui-tooltip-placement"), "right");
    assert.equal(rendered?.getAttribute("data-ui-bind-tooltip-title"), "1");
    assert.equal(rendered?.getAttribute("data-ui-tooltip-title"), "Bound Row Card");
});

test("DomOperationRegistry Attribute updates redraw an open card tooltip in place", () => {
    const anchor = FakeElement.of("ui-button", {
        tabindex: "0",
        "data-ui-tooltip-title": "Initial Title"
    }, "button");

    fakeDocument.body.append(anchor);

    const tooltip = focusByKey(anchor);
    assert.equal(tooltip.querySelector(".ui-tooltip__title")?.textContent, "Initial Title");

    const registry = new DomOperationRegistry();
    registry.apply({
        resolved: { componentId: 1, propertyId: 1, component: real(anchor) } as never,
        operation: { kind: "Attribute", name: "data-ui-tooltip-title" },
        target: real(anchor),
        value: "Updated Title",
        convertedValue: "Updated Title",
        local: false
    });

    assert.equal(tooltip.querySelector(".ui-tooltip__title")?.textContent, "Updated Title");
});

test("card tooltip supports Top centered image layout and resets ui-tooltip--card-top when image is absent or plain", () => {
    const topCard = FakeElement.of("ui-button", {
        tabindex: "0",
        "data-ui-tooltip-title": "Night Relay",
        "data-ui-tooltip-image": "/images/night-street.jpg",
        "data-ui-tooltip-image-placement": "top",
        "data-ui-tooltip": "Centered preview card."
    }, "button");
    const titleOnlyTop = FakeElement.of("ui-button", {
        tabindex: "0",
        "data-ui-tooltip-title": "No Image",
        "data-ui-tooltip-image-placement": "top"
    }, "button");
    const plainButton = FakeElement.of("ui-button", {
        tabindex: "0",
        "data-ui-tooltip": "Plain hint"
    }, "button");

    fakeDocument.body.append(topCard, titleOnlyTop, plainButton);

    const tooltip = focusByKey(topCard);
    assert.equal(tooltip.classes.has("ui-tooltip--card"), true);
    assert.equal(tooltip.classes.has("ui-tooltip--card-top"), true);

    const registry = new DomOperationRegistry();
    registry.apply({
        resolved: { componentId: 2, propertyId: 1, component: real(topCard) } as never,
        operation: { kind: "Attribute", name: "data-ui-tooltip-image-placement", converter: "tooltipImagePlacementAttribute" },
        target: real(topCard),
        value: "Start",
        convertedValue: undefined,
        local: false
    });
    assert.equal(tooltip.classes.has("ui-tooltip--card-top"), false);

    focusByKey(titleOnlyTop);
    assert.equal(tooltip.classes.has("ui-tooltip--card"), true);
    assert.equal(tooltip.classes.has("ui-tooltip--card-top"), false);

    focusByKey(plainButton);
    assert.equal(tooltip.classes.has("ui-tooltip--card"), false);
    assert.equal(tooltip.classes.has("ui-tooltip--card-top"), false);
});

test("table, tree, key-value, and vertical items-view rows default to top-start aligned to cell or node while honoring explicit placement", () => {
    const firstCell = FakeElement.of("ui-table__cell", { tabindex: "0" });
    firstCell.rect = { left: 40, top: 200, width: 120, height: 36 };
    const thirdCell = FakeElement.of("ui-table__cell", { tabindex: "0" });
    thirdCell.rect = { left: 320, top: 200, width: 140, height: 36 };
    const tableRow = FakeElement.of("ui-table__row", { "data-ui-tooltip": "Deployment summary" }).append(firstCell, thirdCell);
    tableRow.rect = { left: 40, top: 200, width: 900, height: 36 };

    const treeNode = FakeElement.of("ui-tree-node", { tabindex: "0" });
    treeNode.rect = { left: 84, top: 260, width: 716, height: 28 };
    const treeRow = FakeElement.of("ui-tree__row", { "data-ui-tooltip": "Indented folder" }).append(treeNode);
    treeRow.rect = { left: 40, top: 260, width: 760, height: 28 };

    const kvRow = FakeElement.of("ui-key-value-action__row", { tabindex: "0", "data-ui-tooltip": "Row details" });
    kvRow.rect = { left: 60, top: 320, width: 640, height: 32 };

    const listRowFace = FakeElement.of("ui-text", { tabindex: "0", "data-ui-tooltip": "Stack list row" });
    listRowFace.rect = { left: 72, top: 380, width: 600, height: 32 };
    const listView = FakeElement.of("ui-items-view ui-items-view--stack ui-orientation--vertical")
        .append(FakeElement.of("ui-items-view__host").append(FakeElement.of("ui-items-view__item").append(listRowFace)));

    fakeDocument.body.append(tableRow, treeRow, kvRow, listView);

    const tooltip = fakeDocument.body.querySelector(".ui-tooltip");
    assert.ok(tooltip !== null);
    tooltip.rect = { left: 0, top: 0, width: 160, height: 32 };

    focusByKey(thirdCell);
    assert.equal(tooltip.getAttribute("data-ui-placement"), "top-start");
    assert.equal(tooltip.style.left, "320px");

    tableRow.setAttribute("data-ui-tooltip-placement", "top");
    focusByKey(firstCell);
    assert.equal(tooltip.getAttribute("data-ui-placement"), "top");
    assert.equal(tooltip.style.left, "410px");

    focusByKey(treeNode);
    assert.equal(tooltip.getAttribute("data-ui-placement"), "top-start");
    assert.equal(tooltip.style.left, "84px");

    focusByKey(kvRow);
    assert.equal(tooltip.getAttribute("data-ui-placement"), "top-start");
    assert.equal(tooltip.style.left, "60px");

    focusByKey(listRowFace);
    assert.equal(tooltip.getAttribute("data-ui-placement"), "top-start");
    assert.equal(tooltip.style.left, "72px");
});

test("card tooltip stylesheet keeps display:none when closed, cover-fits 4rem rounded square image, and centers Top variant", () => {
    assert.match(css, /\.ui-tooltip--visible\.ui-tooltip--card\s*\{[\s\S]*display:\s*flex;/);
    assert.doesNotMatch(css, /\n\.ui-tooltip--card\s*\{[^}]*display:\s*flex;/);
    assert.match(css, /\.ui-tooltip--card-top\s*\{[^}]*flex-direction:\s*column;\s*align-items:\s*center;[^}]*text-align:\s*center;/);
    assert.match(css, /\.ui-tooltip__image\s*\{[^}]*width:\s*4rem;\s*height:\s*4rem;[^}]*background-color:[^;]+;\s*object-fit:\s*cover;/);
});
