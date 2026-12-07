// A field with a FormId joins the browser's own form of that id (`form="ui-form-<id>"`), the hidden form the shell writes beside the
// root; a FormId the server could not know (a bound one) gets its form made by the client, once, and a field whose FormId is
// cleared stands in the page's form again.

import assert from "node:assert/strict";
import { beforeEach, test } from "node:test";
import { FakeElement, fakeDocument, installFakeDom, real } from "./fake-dom.ts";

installFakeDom();

const { ensureFormOwners, formElementId, pruneUnusedFormOwners, writeFormOwner } = await import("../src/updates/form-owner.ts");

const HolderSelector = "[data-ui-forms]";

beforeEach(() => {
    fakeDocument.body.children.length = 0;
});

function forms(): FakeElement[] {
    return fakeDocument.body.querySelectorAll(`${HolderSelector} form`);
}

test("a FormId's form is the server's id, whitespace an id cannot hold written as _", () => {
    assert.equal(formElementId("profile"), "ui-form-profile");
    assert.equal(formElementId("sign in\tnow"), "ui-form-sign_in_now");
});

test("a field joins the form the shell wrote, and no second one is made", () => {
    const written = FakeElement.of("", { id: "ui-form-profile", method: "dialog", novalidate: "" }, "form");

    fakeDocument.body.append(FakeElement.of("", { "data-ui-forms": "", hidden: "" }).append(written));

    const field = FakeElement.of("", {}, "input");

    writeFormOwner(real(field), "profile");

    assert.equal(field.getAttribute("form"), "ui-form-profile");
    assert.deepEqual(forms(), [written]);
});

test("a FormId the page holds no form for gets one in a hidden holder beside the root, submitting nowhere", () => {
    const field = FakeElement.of("", {}, "input");

    writeFormOwner(real(field), "security");
    writeFormOwner(real(FakeElement.of("", {}, "button")), "security");

    const holder = fakeDocument.body.querySelector(HolderSelector);
    const [form] = forms();

    assert.equal(holder?.getAttribute("hidden"), "");
    assert.equal(forms().length, 1);
    assert.equal(form.getAttribute("id"), "ui-form-security");
    assert.equal(form.getAttribute("method"), "dialog");
    assert.equal(form.hasAttribute("novalidate"), true);
    assert.equal(field.getAttribute("form"), "ui-form-security");
});

test("a FormId changed re-points the field, drops its unused form, and one cleared puts it back in the page's form", () => {
    const field = FakeElement.of("", {}, "input");

    fakeDocument.body.append(field);

    writeFormOwner(real(field), "draft");
    assert.deepEqual(forms().map(form => form.getAttribute("id")), ["ui-form-draft"]);

    writeFormOwner(real(field), "release");
    assert.equal(field.getAttribute("form"), "ui-form-release");
    assert.deepEqual(forms().map(form => form.getAttribute("id")), ["ui-form-release"]);

    writeFormOwner(real(field), null);
    assert.equal(field.hasAttribute("form"), false);
    assert.deepEqual(forms(), []);

    writeFormOwner(real(field), "release");
    writeFormOwner(real(field), "  ");

    assert.equal(field.hasAttribute("form"), false);
    assert.deepEqual(forms(), []);
});

test("a composed component's companion inputs follow its FormId without touching nested components or radios", () => {
    const startText = FakeElement.of("ui-temporal-input__field", { type: "text" }, "input");
    const endText = FakeElement.of("ui-temporal-input__field", { type: "text" }, "input");
    const valueInput = FakeElement.of("ui-temporal-input__value-input", { type: "hidden" }, "input");
    const endValueInput = FakeElement.of("ui-temporal-input__end-value-input", { type: "hidden" }, "input");
    const fileInput = FakeElement.of("", { type: "file" }, "input");
    const nestedInput = FakeElement.of("", { type: "text" }, "input");
    const nested = FakeElement.of("", { "data-ui-id": "8" }).append(nestedInput);
    const component = FakeElement.of("ui-temporal-input", { "data-ui-id": "4" }).append(startText, endText, valueInput, endValueInput, fileInput, nested);

    fakeDocument.body.append(component);

    writeFormOwner(real(valueInput), "period");

    assert.equal(valueInput.getAttribute("form"), "ui-form-period");
    assert.equal(endValueInput.getAttribute("form"), "ui-form-period");
    assert.equal(startText.getAttribute("form"), "ui-form-period");
    assert.equal(endText.getAttribute("form"), "ui-form-period");
    assert.equal(fileInput.hasAttribute("form"), false);
    assert.equal(nestedInput.hasAttribute("form"), false);

    writeFormOwner(real(valueInput), null);

    assert.equal(startText.hasAttribute("form"), false);
    assert.equal(endText.hasAttribute("form"), false);
    assert.equal(endValueInput.hasAttribute("form"), false);
    assert.deepEqual(forms(), []);
});

test("pruning removes forms of rows that left the page while keeping forms still named inside unmounted templates", () => {
    const rowField = FakeElement.of("", { form: "ui-form-row" }, "input");
    const dialogField = FakeElement.of("", { form: "ui-form-dialog" }, "input");
    const template = FakeElement.of("", { "data-ui-dialog-template": "" }, "template");

    (template as unknown as { content: FakeElement }).content = FakeElement.of("").append(dialogField);

    const root = FakeElement.of("", { "data-ui-root": "" }, "form").append(rowField, template);

    fakeDocument.body.append(root);
    fakeDocument.body.append(
        FakeElement.of("", { "data-ui-forms": "", hidden: "" }).append(
            FakeElement.of("", { id: "ui-form-row", method: "dialog", novalidate: "" }, "form"),
            FakeElement.of("", { id: "ui-form-dialog", method: "dialog", novalidate: "" }, "form")
        )
    );

    rowField.remove();
    pruneUnusedFormOwners();

    assert.deepEqual(forms().map(form => form.getAttribute("id")), ["ui-form-dialog"]);
});

test("the page's fields pointing at a form it lacks get it at start, and a field's own form attribute is left alone", () => {
    const root = FakeElement.of("", { "data-ui-root": "" }, "form").append(
        FakeElement.of("", { form: "ui-form-bound" }, "input"),
        FakeElement.of("", { form: "ui-form-bound" }, "input"),
        FakeElement.of("", { form: "an-authors-form" }, "input")
    );

    fakeDocument.body.append(root);

    ensureFormOwners(real(root));

    assert.deepEqual(forms().map(form => form.getAttribute("id")), ["ui-form-bound"]);
});
