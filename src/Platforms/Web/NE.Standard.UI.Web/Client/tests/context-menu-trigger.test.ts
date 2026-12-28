// Inline `⋮` context-menu trigger button (`IContextMenuButtonComponent.ShowContextMenuButton`): opens and toggles the row's
// `ContextMenu` on click without folding or navigating the row, respects `data-ui-no-context-menu`, and is built identically by
// `MenuRowDecorator` on client-rendered menu rows.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, FakeEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

class FakeMouseEvent extends FakeEvent {
    public readonly clientX = 24;
    public readonly clientY = 16;
    public readonly button: number;

    public constructor(type: string, target: FakeElement, button = 0) {
        super(type);
        this.target = target;
        this.button = button;
    }

    public composedPath(): FakeElement[] {
        const path: FakeElement[] = [];

        for (let current: FakeElement | null = this.target; current !== null; current = current.parent)
            path.push(current);

        return path;
    }
}

class FakeCustomEvent extends FakeEvent {
    public readonly detail: unknown;

    public constructor(type: string, init: { readonly detail?: unknown } = {}) {
        super(type);
        this.detail = init.detail;
    }
}

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, innerWidth: 1280, innerHeight: 900, localStorage: { getItem: () => null, setItem: () => undefined, removeItem: () => undefined } },
    MouseEvent: FakeMouseEvent,
    CustomEvent: FakeCustomEvent,
    getComputedStyle: () => ({ transform: "none", filter: "none", perspective: "none", direction: "ltr" }),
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
    }
});

const { ContextMenuEngine } = await import("../src/interactions/context-menu-engine.ts");
const { MenuGroupEngine } = await import("../src/interactions/menu-group-engine.ts");
const { MenuRowDecorator } = await import("../src/items/menu-row-decorator.ts");
const { RowGripDecorator } = await import("../src/items/row-grip.ts");
const { RowMoreDecorator } = await import("../src/items/row-more.ts");
const { RowDecoratorRegistry } = await import("../src/items/row-decorators.ts");
const { ItemsTemplateRenderer } = await import("../src/items/items-template-renderer.ts");

new ContextMenuEngine({ root: real<ParentNode>(fakeDocument.body) });
new MenuGroupEngine({ root: real<ParentNode>(fakeDocument.body) });

test("clicking a menu row's inline trigger opens and toggles its context menu without unfolding or collapsing the group", () => {
    const rename = FakeElement.of("ui-menu-item", { role: "menuitem", tabindex: "-1" }, "a");
    const popup = FakeElement.of("ui-context-menu", { "data-ui-context-menu": "", role: "menu" }).append(
        FakeElement.of("ui-menu").append(FakeElement.of("ui-menu__host").append(FakeElement.of("ui-menu__item").append(rename)))
    );
    const entry = FakeElement.of("ui-menu-item", { "data-ui-menu-item-kind": "item", "data-ui-context-menu-owner": "", "data-ui-context-menu-button": "" }, "a").append(popup);
    const trigger = FakeElement.of("ui-menu__item-more ui-button ui-button--ghost ui-button--small", {
        type: "button",
        "data-ui-context-menu-trigger": "",
        "data-ui-event-boundary": "",
        tabindex: "-1",
        "aria-haspopup": "menu",
        "aria-expanded": "false"
    }, "button");
    const child = FakeElement.of("ui-menu-item", { "data-ui-menu-item-kind": "item" }, "a");
    const submenu = FakeElement.of("ui-menu__submenu").append(
        FakeElement.of("ui-menu ui-menu--nested").append(FakeElement.of("ui-menu__host").append(FakeElement.of("ui-menu__item").append(child)))
    );
    const groupRow = FakeElement.of("ui-menu__item ui-menu__item--more", { "data-ui-menu-group": "", "data-ui-key": "builds" }).append(entry, trigger, submenu);
    const menu = FakeElement.of("ui-menu ui-orientation--vertical", { "data-ui-id": "1" }).append(FakeElement.of("ui-menu__host", { "data-ui-items-host": "" }).append(groupRow));

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(menu);

    trigger.dispatchEvent(new FakeMouseEvent("pointerover", trigger));
    assert.equal(entry.getAttribute("data-ui-inner-pointer"), "hover", "hovering ⋮ marks the overlaid menu entry so its row wash stays lit");
    trigger.dispatchEvent(new FakeMouseEvent("pointerout", trigger));
    assert.equal(entry.hasAttribute("data-ui-inner-pointer"), false);

    trigger.dispatchEvent(new FakeMouseEvent("click", trigger));

    assert.equal(popup.classList.contains("ui-context-menu--open"), true);
    assert.equal(trigger.getAttribute("aria-expanded"), "true");
    assert.equal(groupRow.hasAttribute("data-ui-menu-open"), false, "clicking ⋮ must not toggle the group");

    trigger.dispatchEvent(new FakeMouseEvent("click", trigger));

    assert.equal(popup.classList.contains("ui-context-menu--open"), false);
    assert.equal(trigger.getAttribute("aria-expanded"), "false");

    groupRow.setAttribute("data-ui-no-context-menu", "");
    trigger.dispatchEvent(new FakeMouseEvent("click", trigger));
    assert.equal(popup.classList.contains("ui-context-menu--open"), false);
});

test("MenuRowDecorator mounts the inline trigger button before the submenu on client-rendered rows", () => {
    const entry = FakeElement.of("ui-menu-item", {
        "data-ui-menu-entry-acting": "",
        "data-ui-context-menu-button": ""
    }, "a");
    const row = FakeElement.of("ui-menu__item").append(entry);
    const submenuMenu = FakeElement.of("ui-menu ui-menu--nested");

    MenuRowDecorator.decorate({
        row: real<Element>(row),
        key: "builds",
        item: { Id: "builds", Kind: "Item", Expanded: true, Items: [{ Id: "b1" }] },
        componentId: 10,
        ancestors: [],
        templates: {
            getVariantTemplate: () => real<HTMLTemplateElement>(FakeElement.of("", {}, "template"))
        } as never,
        renderer: {
            renderFromTemplate: () => real<Element>(submenuMenu)
        } as never
    });

    assert.equal(row.classList.contains("ui-menu__item--more"), true);
    assert.equal(row.children.length, 3);
    assert.equal(row.children[0], entry);
    assert.equal(row.children[1].hasAttribute("data-ui-context-menu-trigger"), true);
    assert.equal(row.children[2].classList.contains("ui-menu__submenu"), true);
});

test("stylesheet hides inline trigger buttons when refused or folded on the root rail, while keeping them inside flyouts", () => {
    assert.match(css, /\.ui-menu__item--more > \.ui-menu-item\s*\{\s*grid-row:\s*1;\s*grid-column:\s*1 \/ -1;\s*\}/);
    assert.match(css, /\.ui-menu__item--more > \.ui-menu__item-more\s*\{\s*grid-row:\s*1;\s*grid-column:\s*2;\s*z-index:\s*1;\s*margin-inline-end:\s*0\.25rem;\s*\}/);
    assert.match(css, /\.ui-menu \.ui-menu__item--more > \.ui-menu-item:where\(:not\(\[data-ui-no-context-menu\], \[data-ui-no-context-menu\] \*\)\)\s*\{[\s\S]*calc\(1\.5rem \+ 0\.5rem\)/);
    assert.match(css, /\.ui-menu__item\[data-ui-no-context-menu\] > \.ui-menu__item-more[\s\S]*display:\s*none;/);
    assert.match(css, /\.ui-tree__row\[data-ui-no-context-menu\] \.ui-tree-node__more[\s\S]*display:\s*none;/);
    assert.match(css, /\.ui-table--row-more > \.ui-table__scroll > \[data-ui-items-host\] > \.ui-table__row:is\(\[data-ui-no-context-menu\], :not\(\[data-ui-context-menu-owner\]\)\) > \.ui-row__more[\s\S]*visibility:\s*hidden;/);
    assert.match(css, /\.ui-text:is\(\[data-ui-no-context-menu\], :not\(\[data-ui-context-menu-owner\]\), \[data-ui-no-context-menu\] \*\) > \.ui-text__more\s*\{\s*display:\s*none;\s*\}/);
    assert.match(css, /\.ui-menu:is\(\[data-ui-collapsed\]:not\(\[data-ui-folding\], \.ui-menu--rail\), \.ui-menu--rail\) \.ui-menu__item-more:not\(\[data-ui-menu-flyout\] \*\)\s*\{\s*display:\s*none;\s*\}/);

    // Own disabled opacity applies only outside `.ui-disabled` subtrees so ancestor `.ui-disabled` never double-multiplies `0.48 * 0.48`.
    for (const guarded of [
        /\.ui-row__more:not\(\.ui-disabled, \.ui-disabled \*\)\s*\{\s*opacity:\s*var\(--ui-disabled-opacity,\s*0\.48\);\s*\}/,
        /\.ui-tree-node__more:not\(\.ui-disabled, \.ui-disabled \*\),[\s\S]*?opacity:\s*var\(--ui-disabled-opacity,\s*0\.48\);/,
        /\.ui-text__more:not\(\.ui-disabled, \.ui-disabled \*\)\s*\{\s*opacity:\s*var\(--ui-disabled-opacity,\s*0\.48\);\s*\}/,
        /\.ui-menu__item-more:not\(\.ui-disabled, \.ui-disabled \*\)\s*\{\s*opacity:\s*var\(--ui-disabled-opacity,\s*0\.48\);\s*\}/
    ])
        assert.match(css, guarded);
});

test("ItemsTemplateRenderer.decorateRow runs space-separated composite row decorators (`grip more`) in order", () => {
    const rowDecorators = new RowDecoratorRegistry();
    rowDecorators.register(RowGripDecorator);
    rowDecorators.register(RowMoreDecorator);

    const renderer = new ItemsTemplateRenderer(
        { getBindingsForComponent: () => [], getItemsTemplate: () => undefined } as never,
        { getTemplate: () => undefined, getVariantTemplate: () => undefined } as never,
        { converters: { convert: (_n: string, v: unknown) => v }, rowDecorators },
        { apply: () => undefined },
        { set: () => undefined } as never
    );

    const row = FakeElement.of("ui-table__row", { "data-ui-context-menu-owner": "" });
    renderer.decorateRow("grip more", real<Element>(row), { Id: "r1" }, "r1", 10, []);

    assert.equal(row.children.length, 2);
    assert.equal(row.children[0].classList.contains("ui-row__grip"), true);
    assert.equal(row.children[1].classList.contains("ui-row__more"), true);
    assert.equal(row.children[1].hasAttribute("data-ui-context-menu-trigger"), true);
});
