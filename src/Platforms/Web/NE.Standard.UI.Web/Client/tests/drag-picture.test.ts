// A dragged row's picture drawn by the page: the browser's own a blank pixel, a copy in the top layer where the row stood, following
// the pointer from where the press took the row, its look frozen inline and none of its marks, gone when the drag drops or ends.

import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

class FakeImage {
    public src = "";
}

class FakeDragEvent extends FakeEvent {
    public clientX = 0;
    public clientY = 0;
    public relatedTarget: FakeElement | null = null;
}

/** A computed style of two properties and a custom one; a row's icon draws a `::before`. */
function computed(element: FakeElement, pseudo?: string): Record<string, unknown> {
    const gridProps: Record<string, string> = element.classes.has("ui-tree-node__text")
        ? { "grid-template-columns": "16px 80px", "column-gap": "6px" }
        : element.classes.has("ui-text__body")
            ? { "grid-template-columns": "subgrid", "column-gap": "normal", "grid-column-start": "1", "grid-column-end": "-1" }
            : {};
    const values: Record<string, string> = pseudo === undefined
        ? {
            color: element.classes.has("ui-icon") ? "red" : "white",
            opacity: "0.45",
            "box-shadow": "none",
            transform: "none",
            "line-clamp": "none",
            "overflow-clip-margin": "4px",
            "text-decoration-thickness": "1px",
            "text-underline-offset": "2px",
            "transition-duration": "150ms",
            "animation-name": "pulse",
            "--ui-wash": "x",
            ...gridProps
        }
        : { content: element.classes.has("ui-icon") && pseudo === "::before" ? "\"\"" : "none", "mask-image": "url(\"a.svg\")" };
    const names = Object.keys(values);

    return { ...Object.fromEntries(names.map((name, index) => [index, name])), length: names.length, content: values.content, getPropertyValue: (name: string) => values[name] ?? "" };
}

installFakeDom({ Image: FakeImage, DragEvent: FakeDragEvent, getComputedStyle: computed });

const { giveDragPicture, showPointerDragPicture } = await import("../src/interactions/drag-picture.ts");

type Picture = { readonly row: FakeElement; readonly picture: FakeElement; readonly image: { element: unknown; x: number; y: number } };

function drag(): Picture {
    const row = FakeElement.of("ui-tree__row", { "data-ui-key": "a", role: "treeitem" }).append(
        FakeElement.of("ui-icon"),
        FakeElement.of("ui-text", { "data-ui-id": "7" }),
        FakeElement.of("ui-press-wave")
    );
    const start = Object.assign(new FakeDragEvent("dragstart"), { clientX: 50, clientY: 110 });
    const image = { element: null as unknown, x: -1, y: -1 };
    const transfer = { setDragImage: (element: unknown, x: number, y: number) => Object.assign(image, { element, x, y }) };

    row.rect = { left: 20, top: 100, width: 500, height: 28 };
    fakeDocument.body.append(row);
    giveDragPicture(real<DragEvent>(start), real<DataTransfer>(transfer), real(row));

    return { row, picture: fakeDocument.body.querySelector(".ui-drag-picture")!, image };
}

test("the browser draws a blank pixel, and the page the row in the top layer where it stood", () => {
    const { row, picture, image } = drag();

    assert.ok(image.element instanceof FakeImage);
    assert.deepEqual([image.x, image.y], [0, 0]);
    assert.equal(picture.popoverOpen, true);
    assert.equal(picture.style.transform, "translate(20px, 100px)");
    assert.equal(picture.style.width, "500px");

    picture.remove();
    row.remove();
});

test("the copy wears its look inline and none of the row's marks, at full strength and without a press's wave", () => {
    const { row, picture } = drag();
    const copy = picture.children.find(child => child.tagName === "div")!;
    const [icon, text] = copy.children;

    assert.equal(copy.className, "");
    assert.equal(copy.getAttributeNames().filter(name => name !== "style").length, 0);
    assert.equal(copy.style.color, "white");
    assert.equal(copy.style.opacity, "1");
    assert.equal(copy.style["--ui-wash"], undefined);
    assert.equal(copy.style["transition-duration"], undefined);
    assert.equal(copy.style["animation-name"], undefined);
    assert.equal(copy.style["box-shadow"], undefined);
    assert.equal(copy.style["line-clamp"], undefined);
    assert.equal(copy.style["overflow-clip-margin"], "4px");
    assert.equal(copy.style["text-decoration-thickness"], "1px");
    assert.equal(copy.style["text-underline-offset"], "2px");
    assert.equal(copy.children.length, 2);
    assert.equal(text.getAttribute("data-ui-id"), null);
    assert.equal(icon.style.color, "red");
    // The icon's mask is a rule of the picture's own, aimed at the icon by its number.
    assert.match(picture.children.find(child => child.tagName === "style")!.textContent, /\[data-ui-drag-part="0"\]::before \{ content: ""; mask-image: url\("a\.svg"\); \}/);
    assert.equal(icon.getAttribute("data-ui-drag-part"), "0");

    picture.remove();
    row.remove();
});

test("the picture follows the pointer from where the press took the row, and goes when the drag ends at the row", () => {
    const { row, picture } = drag();

    fakeDocument.documentElement.dispatchEvent(Object.assign(new FakeDragEvent("dragover"), { clientX: 200, clientY: 300 }));
    assert.equal(picture.style.transform, "translate(170px, 290px)");

    row.dispatchEvent(new FakeDragEvent("dragend"));
    assert.equal(fakeDocument.body.querySelector(".ui-drag-picture"), null);

    row.remove();
});

test("a drop on the page takes the picture away, and a new drag one a drag left behind", () => {
    const first = drag();

    fakeDocument.documentElement.dispatchEvent(new FakeDragEvent("drop"));
    assert.equal(fakeDocument.body.querySelector(".ui-drag-picture"), null);

    drag();
    drag();
    assert.equal(fakeDocument.body.querySelectorAll(".ui-drag-picture").length, 1);

    first.row.remove();
});

test("a compact pictureSource lifts a padded label pill instead of the full-width row and clamps a far-end press under the pointer", () => {
    const body = FakeElement.of("ui-text__body").append(FakeElement.of("ui-text__title"));
    const label = FakeElement.of("ui-tree-node__text").append(FakeElement.of("ui-icon"), body);
    const row = FakeElement.of("ui-tree__row", { "data-ui-key": "a", role: "treeitem" }).append(label);
    const start = Object.assign(new FakeDragEvent("dragstart"), { clientX: 400, clientY: 114 });
    const transfer = { setDragImage: () => undefined };

    row.rect = { left: 20, top: 100, width: 500, height: 28 };
    label.rect = { left: 68, top: 104, width: 102, height: 20 };
    fakeDocument.body.append(row);

    giveDragPicture(real<DragEvent>(start), real<DataTransfer>(transfer), real(row), real(label));

    const picture = fakeDocument.body.querySelector(".ui-drag-picture")!;
    const copyLabel = picture.children.find(child => child.tagName === "div")!;
    const copyBody = copyLabel.children[1];

    assert.equal(picture.style.width, "118px");
    assert.equal(picture.style.height, "28px");
    assert.equal(picture.style.padding, "4px 8px");
    // Un-subgridded `.ui-text__body` inherits its parent `.ui-tree-node__text` column-gap so icon and title stay spaced apart.
    assert.equal(copyBody.style["grid-template-columns"], "16px 80px");
    assert.equal(copyBody.style["column-gap"], "6px");
    // Pressed at x=400 in the empty tail of the 500 px row: clamped to the pill's right inner edge (offsetX = 118 - 8 = 110 -> left = 290).
    assert.equal(picture.style.transform, "translate(290px, 100px)");
    assert.equal(label.style.flex, undefined);
    assert.equal(label.style.width, undefined);
    assert.equal(label.style.maxWidth, undefined);

    row.dispatchEvent(new FakeDragEvent("dragend"));
    assert.equal(fakeDocument.body.querySelector(".ui-drag-picture"), null);
    row.remove();
});

test("showPointerDragPicture supports a compact pictureSource and moves and removes the pill", () => {
    const label = FakeElement.of("ui-text").append(FakeElement.of("ui-icon"));
    const row = FakeElement.of("ui-table__row", { "data-ui-key": "a" }).append(label);

    row.rect = { left: 20, top: 100, width: 600, height: 32 };
    label.rect = { left: 32, top: 106, width: 96, height: 20 };
    fakeDocument.body.append(row);

    const handle = showPointerDragPicture(real(row), 500, 116, real(label));

    assert.ok(handle !== null);

    const picture = fakeDocument.body.querySelector(".ui-drag-picture")!;

    assert.equal(picture.style.width, "112px");
    assert.equal(picture.style.height, "28px");
    assert.equal(picture.style.padding, "4px 8px");
    // Pressed far to the right of the pill: clamped to offsetX = 112 - 8 = 104 -> left = 396.
    assert.equal(picture.style.transform, "translate(396px, 102px)");

    handle.move(520, 216);
    assert.equal(picture.style.transform, "translate(416px, 202px)");

    handle.finish();
    assert.equal(fakeDocument.body.querySelector(".ui-drag-picture"), null);
    row.remove();
});

test("touch drag lifts the preview clear above clientY, centers compact pills, clamps to viewport margins, and flips near the top edge", () => {
    const previousRect = fakeDocument.documentElement.rect;

    fakeDocument.documentElement.rect = { left: 0, top: 0, width: 390, height: 844 };

    try {
        const label = FakeElement.of("ui-text").append(FakeElement.of("ui-icon"));
        const row = FakeElement.of("ui-table__row", { "data-ui-key": "a" }).append(label);

        row.rect = { left: 16, top: 200, width: 358, height: 36 };
        label.rect = { left: 28, top: 208, width: 96, height: 20 };
        fakeDocument.body.append(row);

        // Pressed on an End drag handle at x=370, y=218: pill (112x28) centers on 370 -> 314 clamped to 390 - 112 - 4 = 274, top = 218 - 28 - 32 = 158.
        const handle = showPointerDragPicture(real(row), 370, 218, real(label), true);

        assert.ok(handle !== null);

        const picture = fakeDocument.body.querySelector(".ui-drag-picture")!;

        assert.equal(picture.style.transform, "translate(274px, 158px)");

        // Dragged to center of screen (x=195, y=300): left = 195 - 56 = 139, top = 300 - 28 - 32 = 240.
        handle.move(195, 300);
        assert.equal(picture.style.transform, "translate(139px, 240px)");

        // Dragged near top viewport edge (x=20, y=40): left clamps to 4, above = 40 - 28 - 32 = -20 < 4 so flips below to 40 + 32 = 72.
        handle.move(20, 40);
        assert.equal(picture.style.transform, "translate(4px, 72px)");

        handle.finish();
        row.remove();
    }
    finally {
        fakeDocument.documentElement.rect = previousRect;
    }
});

test("when Shadow DOM exists, the copy and its pseudo rules mount inside an open shadow root without light-DOM children", () => {
    const previousAttach = (FakeElement.prototype as unknown as Record<string, unknown>).attachShadow;

    (FakeElement.prototype as unknown as Record<string, unknown>).attachShadow = function (this: FakeElement): FakeElement {
        const root = new FakeElement("shadow-root");

        (this as unknown as Record<string, unknown>).shadowRoot = root;

        return root;
    };

    try {
        const row = FakeElement.of("ui-tree__row", { "data-ui-key": "a" }).append(FakeElement.of("ui-icon"));
        const start = Object.assign(new FakeDragEvent("dragstart"), { clientX: 50, clientY: 110 });
        const transfer = { setDragImage: () => undefined };

        row.rect = { left: 20, top: 100, width: 300, height: 28 };
        fakeDocument.body.append(row);

        giveDragPicture(real<DragEvent>(start), real<DataTransfer>(transfer), real(row));

        const picture = fakeDocument.body.querySelector(".ui-drag-picture")!;
        const shadowRoot = (picture as unknown as { shadowRoot?: FakeElement }).shadowRoot;

        assert.ok(shadowRoot !== undefined, "copy should mount inside an open shadow root");
        assert.equal(picture.children.length, 0, "light DOM of picture stays empty when shadow root is used");
        assert.equal(picture.style.transform, "translate(20px, 100px)");

        const sheetText = shadowRoot.children.find(child => child.tagName === "style")!.textContent;

        assert.match(sheetText, /\*, ::before, ::after \{ box-sizing: border-box; \}/);
        assert.match(sheetText, /^\[data-ui-drag-part="0"\]::before \{/m);
        assert.doesNotMatch(sheetText, /\.ui-drag-picture \[data-ui-drag-part=/);

        fakeDocument.documentElement.dispatchEvent(Object.assign(new FakeDragEvent("dragover"), { clientX: 200, clientY: 300 }));
        assert.equal(picture.style.transform, "translate(170px, 290px)");

        row.dispatchEvent(new FakeDragEvent("dragend"));
        row.remove();
    }
    finally {
        (FakeElement.prototype as unknown as Record<string, unknown>).attachShadow = previousAttach;
    }
});
