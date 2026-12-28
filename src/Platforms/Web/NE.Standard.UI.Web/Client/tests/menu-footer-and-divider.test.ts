// A menu's toggle alignment, divider, footer separator, and pinned footer entries: search narrows only the main host while
// keyboard navigation and group flyouts span main and footer entries as one menu.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";
import { FakeElement, FakeEvent, FakeInput, FakeKeyboardEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

installFakeDom({
    window: { addEventListener: () => undefined, setTimeout, innerWidth: 1280, innerHeight: 900, localStorage: { getItem: () => null, setItem: () => undefined, removeItem: () => undefined } },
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

const { MenuEngine } = await import("../src/interactions/menu-engine.ts");
const { MenuGroupEngine, isFlyoutGroup, menuWalk } = await import("../src/interactions/menu-group-engine.ts");
const { MenuSearchEngine } = await import("../src/interactions/menu-search-engine.ts");

function entry(title: string): FakeElement {
    const words = FakeElement.of("ui-text__title");

    words.textContent = title;

    return FakeElement.of("ui-menu-item", { "data-ui-menu-item-kind": "item" }, "a").append(words);
}

function item(element: FakeElement): FakeElement {
    return FakeElement.of("ui-menu__item").append(element);
}

test("menu collapse toggle shares the 34px bordered-entry icon column, collapsed badge headers drop their 0.5em grid gap, and collapsible bar keeps a 1.75rem floor", () => {
    assert.match(css, /\.ui-collapsible__bar\s*\{[^}]*min-height:\s*1\.75rem;/);
    assert.match(css, /\.ui-menu > \.ui-collapsible__toggle,\s*\.ui-menu > \.ui-collapsible__bar > \.ui-collapsible__toggle\s*\{\s*width:\s*calc\(2rem \+ 2px\);\s*\}/);
    assert.match(css, /\.ui-menu\[data-ui-collapsed\]:not\(\[data-ui-folding\], \.ui-menu--rail\) \.ui-menu-item:not\(\[data-ui-menu-flyout\] \*?\)\.ui-button > \.ui-button__content\.ui-text > \.ui-text__body > \.ui-text__header\s*\{\s*display:\s*flex;\s*column-gap:\s*0;\s*width:\s*auto;\s*\}/);
});

test("menu divider and footer separator draw 1px borders, symmetrical 0.5rem divider padding, and full-height side-region stretch", () => {
    assert.match(css, /\.ui-menu--divider:not\(\.ui-menu--rail\)\s*\{[^}]*padding:\s*var\(--ui-padding[^;]*,\s*0\.5rem\)+;/);
    assert.match(css, /\.ui-menu--divider\.ui-orientation--vertical\s*\{\s*border-inline-end:\s*1px solid var\(--ui-color-border\);\s*\}/);
    assert.match(css, /\.ui-menu--divider\.ui-orientation--vertical\.ui-side--right\s*\{\s*border-inline-end:\s*0;\s*border-inline-start:\s*1px solid var\(--ui-color-border\);\s*\}/);
    assert.match(css, /\.ui-menu--divider\.ui-orientation--horizontal\s*\{\s*border-block-end:\s*1px solid var\(--ui-color-border\);\s*\}/);
    assert.match(css, /\.ui-menu\.ui-orientation--vertical\.ui-menu--footer-separator > \.ui-menu__footer\s*\{\s*border-block-start:\s*1px solid var\(--ui-color-border\);\s*\}/);
    assert.match(css, /:is\(\[data-ui-region="left-side"\]:not\(\[data-ui-bottom-bar\]\), \[data-ui-region="right-side"\]\) > \.ui-menu\.ui-orientation--vertical:only-child\s*\{\s*flex:\s*1 0 auto;\s*\}/);
});

test("footer items stay untouched during search and share one roving keyboard walk and collapsed flyout rule with main items", () => {
    const input = new FakeInput("search");
    const plans = entry("Plans");
    const builds = entry("Builds");
    const settings = entry("Settings");
    const footerGroupEntry = entry("Account");
    const footerSubmenu = FakeElement.of("ui-menu__submenu").append(
        FakeElement.of("ui-menu ui-menu--nested").append(FakeElement.of("ui-menu__host").append(item(entry("Profile"))))
    );
    const footerGroup = FakeElement.of("ui-menu__item", { "data-ui-menu-group": "", "data-ui-key": "account" }).append(footerGroupEntry, footerSubmenu);
    const host = FakeElement.of("ui-menu__host").append(item(plans), item(builds));
    const footerHost = FakeElement.of("ui-menu__host").append(footerGroup, item(settings));
    const footer = FakeElement.of("ui-menu__footer ui-collapsible__content", { "data-ui-id": "2" }).append(footerHost);
    const templateWords = FakeElement.of("ui-text");

    templateWords.textContent = "Nothing to show.";

    const emptyTemplate = Object.assign(FakeElement.of("", { "data-ui-empty-template": "" }, "template"), {
        content: { cloneNode: () => ({ firstElementChild: templateWords }) }
    });
    const menu = FakeElement.of("ui-menu ui-orientation--vertical", { "data-ui-id": "1", "data-ui-menu-search": "", lang: "en" }).append(
        emptyTemplate,
        FakeElement.of("ui-collapsible__bar").append(input),
        host,
        footer
    );

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(menu);

    new MenuGroupEngine({ root: real<ParentNode>(fakeDocument.body) });
    new MenuEngine({ root: real<ParentNode>(fakeDocument.body) });
    new MenuSearchEngine({ root: real<ParentNode>(fakeDocument.body) });

    assert.deepEqual(menuWalk(real<HTMLElement>(menu)), [plans, builds, footerGroupEntry, settings]);
    assert.equal(plans.tabIndex, 0);
    assert.equal(settings.tabIndex, -1);

    builds.focus();
    builds.dispatchEvent(new FakeKeyboardEvent("ArrowDown", builds));
    assert.equal(fakeDocument.activeElement, footerGroupEntry);

    footerGroupEntry.dispatchEvent(new FakeKeyboardEvent("ArrowDown", footerGroupEntry));
    assert.equal(fakeDocument.activeElement, settings);

    input.value = "zzz";
    input.dispatchEvent(new FakeEvent("input"));

    assert.equal(host.querySelectorAll("[data-ui-menu-unmatched]").length, 2);
    assert.equal(footerHost.querySelectorAll("[data-ui-menu-unmatched]").length, 0);
    assert.notEqual(host.querySelector(":scope > [data-ui-empty-placeholder]"), null);
    assert.equal(footerHost.querySelector(":scope > [data-ui-empty-placeholder]"), null);

    menu.setAttribute("data-ui-collapsed", "");
    assert.equal(isFlyoutGroup(real<HTMLElement>(footerGroup)), true);
});
