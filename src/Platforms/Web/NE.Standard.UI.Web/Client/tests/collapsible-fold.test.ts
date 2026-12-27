// A fold's slide: the component moves along its fold, and across it too when the fold changes that size as well (a panel folded
// to its switch), while the content holds its open size on each moving axis and fades only where it ends closed.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

installFakeDom();

const { CollapsibleEngine, foldKeyframes } = await import("../src/interactions/collapsible-engine.ts");

const open = { component: 336, componentAcross: 650, content: 334, contentAcross: 612, bar: 0, toggleX: 0, toggleY: 0 };
const box = { component: 71, componentAcross: 38, content: 0, contentAcross: 0, bar: 0, toggleX: 0, toggleY: 0 };

test("a panel folded to its switch slides both edges, and its content holds its open box and fades in", () => {
    const frames = foldKeyframes("width", box, open, false);

    assert.deepEqual(frames?.component, [{ width: "71px", height: "38px" }, { width: "336px", height: "650px" }]);
    assert.deepEqual(frames?.content, [
        { width: "334px", height: "612px", visibility: "visible", opacity: 0 },
        { width: "334px", height: "612px", visibility: "visible", opacity: 1 }
    ]);
});

test("folding it again runs the same way back, fading the content out", () => {
    const frames = foldKeyframes("width", open, box, true);

    assert.deepEqual(frames?.component, [{ width: "336px", height: "650px" }, { width: "71px", height: "38px" }]);
    assert.equal(frames?.content[0].opacity, 1);
    assert.equal(frames?.content[1].opacity, 0);
});

test("a rail as tall as it was open slides along its fold alone, and its content keeps showing", () => {
    const rail = { component: 56, componentAcross: 800, content: 40, contentAcross: 760, bar: 0, toggleX: 0, toggleY: 0 };
    const wide = { component: 240, componentAcross: 800, content: 224, contentAcross: 760, bar: 0, toggleX: 0, toggleY: 0 };
    const frames = foldKeyframes("width", wide, rail, true);

    assert.deepEqual(frames?.component, [{ width: "240px" }, { width: "56px" }]);
    assert.deepEqual(frames?.content, [
        { width: "224px", visibility: "visible", opacity: 1 },
        { width: "224px", visibility: "visible", opacity: 1 }
    ]);
});

test("a sidebar's search keeps its open width and fades, and its switch slides to where the rail centres it", () => {
    const column = { component: 180, componentAcross: 800, content: 180, contentAcross: 760, bar: 144, toggleX: 0, toggleY: 0 };
    const rail = { component: 32, componentAcross: 800, content: 32, contentAcross: 760, bar: 0, toggleX: 2, toggleY: 0 };
    const folding = foldKeyframes("width", column, rail, true);
    const unfolding = foldKeyframes("width", rail, column, false);

    assert.deepEqual(folding?.bar, [{ width: "144px", flexShrink: 0, opacity: 1 }, { width: "144px", flexShrink: 0, opacity: 0 }]);
    assert.deepEqual(folding?.toggle, [{ transform: "translate(0px, 0px)" }, { transform: "translate(2px, 0px)" }]);
    assert.deepEqual(unfolding?.bar, [{ width: "144px", flexShrink: 0, opacity: 0 }, { width: "144px", flexShrink: 0, opacity: 1 }]);
    assert.deepEqual(unfolding?.toggle, [{ transform: "translate(2px, 0px)" }, { transform: "translate(0px, 0px)" }]);
    assert.equal(foldKeyframes("width", open, box, true)?.toggle, null, "a switch that stays put plays nothing");
});

test("nothing moves, nothing plays", () => {
    assert.equal(foldKeyframes("height", open, open, true), null);
});

test("collapsing an in-flow side menu holds its side region width only during collapsed measurement and skips inline visibility-motion", () => {
    const toggle = FakeElement.of("ui-collapsible__toggle", { "data-ui-collapse-toggle": "" }, "button");
    const content = FakeElement.of("ui-collapsible__content");
    const menu = FakeElement.of("ui-menu ui-collapsible ui-side--left").append(toggle, content);
    const region = FakeElement.of("", { "data-ui-region": "left-side" }).append(menu);
    const regionWidthsDuringMeasure: string[] = [];
    const inlineVisibilityWrites: string[] = [];

    const noopAnimate = () => ({
        finished: new Promise<void>(() => {}),
        cancel: () => {}
    });

    const regionStyle = real<CSSStyleDeclaration>(region.style);
    const menuStyle = real<CSSStyleDeclaration>(menu.style);

    Object.assign(region, {
        getBoundingClientRect: () => ({ left: 0, top: 0, right: 242, bottom: 800, width: 242, height: 800 })
    });
    Object.assign(content, { animate: noopAnimate });
    Object.assign(toggle, { animate: noopAnimate });
    Object.assign(menu, {
        getBoundingClientRect: () => {
            regionWidthsDuringMeasure.push(regionStyle.getPropertyValue("width"));
            const collapsed = menu.hasAttribute("data-ui-collapsed") && !menu.hasAttribute("data-ui-folding");

            return { left: 0, top: 0, right: collapsed ? 36 : 210, bottom: 600, width: collapsed ? 36 : 210, height: 600 };
        },
        animate: noopAnimate
    });
    const origSetProperty = menuStyle.setProperty.bind(menuStyle);
    menuStyle.setProperty = (name: string, value: string | null): void => {
        if (name === "--ui-visibility-motion" && value !== null)
            inlineVisibilityWrites.push(value);

        origSetProperty(name, value);
    };

    fakeDocument.body.children.length = 0;
    fakeDocument.body.append(region);
    new CollapsibleEngine({ root: real<ParentNode>(fakeDocument.body) });

    toggle.dispatchEvent(new FakeEvent("click"));

    assert.deepEqual(regionWidthsDuringMeasure, ["", "242px"]);
    assert.equal(regionStyle.getPropertyValue("width"), "");
    assert.deepEqual(inlineVisibilityWrites, []);
    assert.equal(menu.hasAttribute("data-ui-collapsed"), true);
    assert.equal(menu.hasAttribute("data-ui-folding"), true);
});
