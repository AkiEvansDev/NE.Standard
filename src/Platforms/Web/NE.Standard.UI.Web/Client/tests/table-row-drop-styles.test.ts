// A table row's drop line spans the grip column at the same edge as its cells: `.ui-hit-area()` on the grip stays lower-specificity
// via `:where(...)` so the drop rule resets `inset: auto 0` (putting `after` at the bottom instead of pinned to the top), and
// `.ui-drag-picture` isolates layout/style without clipping its shadow.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/ui.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

const row = ".ui-table > .ui-table__scroll > [data-ui-items-host] > .ui-table__row";
const grippedRow = ".ui-table:where([data-ui-rows-drag-handle]:is([data-ui-rows-draggable], [data-ui-drag-kind])) > .ui-table__scroll > [data-ui-items-host] > .ui-table__row";

function declarations(selector: string): string {
    for (let start = css.indexOf(`${selector} {`); start >= 0; start = css.indexOf(`${selector} {`, start + 1)) {
        const before = css.slice(0, start).trimEnd().at(-1);

        if (before === undefined || before === "{" || before === "}")
            return css.slice(css.indexOf("{", start) + 1, css.indexOf("}", start));
    }

    assert.fail(`No rule for ${selector}.`);
}

test("the table grip's hit-area uses :where(...) and the drop-line rule resets inset so before and after align with the cells", () => {
    const hitArea = declarations(`${grippedRow} > .ui-row__grip::after`);
    const dropBase = declarations(`${row}[data-ui-row-drop] > .ui-row__grip::after`);
    const dropBefore = declarations(`${row}[data-ui-row-drop="before"] > .ui-row__grip::after`);
    const dropAfter = declarations(`${row}[data-ui-row-drop="after"] > .ui-row__grip::after`);

    assert.match(hitArea, /inset: min\(0px, calc\(50% - 24px \/ 2\)\);/);
    assert.match(dropBase, /inset: auto 0;/);
    assert.match(dropBase, /height: 2px;/);
    assert.match(dropBefore, /top: 0;/);
    assert.match(dropAfter, /bottom: 0;/);

    const moreRow = ".ui-table--row-more > .ui-table__scroll > [data-ui-items-host] > .ui-table__row";
    const moreBase = declarations(`${moreRow}[data-ui-row-drop]::before`);
    const moreBefore = declarations(`${moreRow}[data-ui-row-drop="before"]::before`);
    const moreAfter = declarations(`${moreRow}[data-ui-row-drop="after"]::before`);

    assert.match(moreBase, /grid-row: 1;/);
    assert.match(moreBase, /grid-column: -2;/);
    assert.match(moreBase, /justify-self: stretch;/);
    assert.match(moreBase, /height: 2px;/);
    assert.match(moreBefore, /align-self: start;/);
    assert.match(moreAfter, /align-self: end;/);
    assert.match(css, /\.ui-table--row-more\[data-ui-table-scrollbar\] > \.ui-table__scroll > \[data-ui-items-host\] > \.ui-table__row\[data-ui-row-drop\]::before\s*\{\s*margin-inline-end:\s*var\(--ui-scrollbar-room\);\s*\}/);
});

test("drag picture isolates layout and style and promotes compositing without clipping its elevation shadow", () => {
    const picture = declarations(".ui-drag-picture");

    assert.match(picture, /contain: layout style;/);
    assert.match(picture, /will-change: transform;/);
    assert.doesNotMatch(picture, /contain:[^;]*paint/);
});
