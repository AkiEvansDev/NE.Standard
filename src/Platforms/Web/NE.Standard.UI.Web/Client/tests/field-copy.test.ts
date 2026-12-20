import assert from "node:assert/strict";
import test from "node:test";
import { FakeElement, FakeEvent, FakeInput, fakeDocument, installFakeDom, real } from "./fake-dom.ts";
import type { DomRegistry } from "../src/addressing/dom-registry.ts";

let writtenClipboard: string | null = null;
let clipboardFails = false;
let permissionResult: NotificationPermission = "denied";

installFakeDom({
    window: { isSecureContext: true, addEventListener: () => undefined, setTimeout, clearTimeout, scrollTo: () => undefined, location: { origin: "https://app.test", pathname: "/", search: "", hash: "" } },
    location: { origin: "https://app.test", pathname: "/", search: "", hash: "" }
});

Object.defineProperty(globalThis.navigator, "clipboard", {
    configurable: true,
    value: {
        writeText: async (text: string) => {
            if (clipboardFails)
                throw new Error("denied");
            writtenClipboard = text;
        }
    }
});

Object.defineProperty(globalThis, "Notification", {
    configurable: true,
    value: {
        permission: "default",
        requestPermission: async () => permissionResult
    }
});

const { EffectRegistry } = await import("../src/effects/effect-registry.ts");
const { ValueReaderRegistry } = await import("../src/extensions/value-readers.ts");
const { FieldCopyEngine } = await import("../src/interactions/field-copy-engine.ts");
const { expandField } = await import("../src/interactions/field-expand-engine.ts");

const dom = real<DomRegistry>({ findComponent: () => null, findEveryComponent: () => [] });

test("CopyToClipboard shows its notification only after the clipboard write succeeds", async () => {
    const shown: { readonly message: unknown; readonly tone?: unknown }[] = [];
    const registry = new EffectRegistry(real({
        notifications: { show: (options: { readonly message: unknown; readonly tone?: unknown }) => { shown.push(options); return real(new FakeElement("div")); }, announce: () => undefined }
    }));

    writtenClipboard = null;
    clipboardFails = false;
    registry.apply({
        effect: { kind: "CopyToClipboard", text: "alpha", message: { key: "ui.notification.copied" }, tone: "Info" },
        dom
    });
    await new Promise(settle => setTimeout(settle, 0));

    assert.equal(writtenClipboard, "alpha");
    assert.deepEqual(shown, [{ message: { key: "ui.notification.copied" }, tone: "Info" }]);

    const warn = console.warn;
    console.warn = () => undefined;
    try {
        clipboardFails = true;
        registry.apply({
            effect: { kind: "CopyToClipboard", text: "beta", message: { key: "ui.notification.copied" }, tone: "Info" },
            dom
        });
        await new Promise(settle => setTimeout(settle, 0));
    }
    finally {
        console.warn = warn;
        clipboardFails = false;
    }

    assert.equal(shown.length, 1);
});

test("RequestNotificationPermission shows its denied notification only when the browser answers denied", async () => {
    const shown: { readonly message: unknown; readonly tone?: unknown }[] = [];
    let stateChanges = 0;
    const registry = new EffectRegistry(real({
        notifications: { show: (options: { readonly message: unknown; readonly tone?: unknown }) => { shown.push(options); return real(new FakeElement("div")); }, announce: () => undefined },
        clientStateChanged: () => { stateChanges++; }
    }));

    permissionResult = "granted";
    registry.apply({
        effect: { kind: "RequestNotificationPermission", deniedMessage: { text: "Blocked." }, deniedTone: "Warning" },
        dom
    });
    await new Promise(settle => setTimeout(settle, 0));
    assert.equal(stateChanges, 1);
    assert.equal(shown.length, 0);

    permissionResult = "denied";
    registry.apply({
        effect: { kind: "RequestNotificationPermission", deniedMessage: { text: "Blocked." }, deniedTone: "Danger" },
        dom
    });
    await new Promise(settle => setTimeout(settle, 0));
    assert.equal(stateChanges, 2);
    assert.deepEqual(shown, [{ message: { text: "Blocked." }, tone: "Danger" }]);
});

test("FieldCopyEngine copies a field's live value inline, while expanded in the modal dialog, and silently when marked", async () => {
    fakeDocument.body.children.length = 0;
    const shown: { readonly message: unknown; readonly tone?: unknown }[] = [];
    const valueReaders = new ValueReaderRegistry();
    const effects = new EffectRegistry(real({
        valueReaders,
        notifications: { show: (options: { readonly message: unknown; readonly tone?: unknown }) => { shown.push(options); return real(new FakeElement("div")); }, announce: () => undefined }
    }));

    new FieldCopyEngine({ root: real<ParentNode>(fakeDocument.body), effects });

    const copyBtn = FakeElement.of("ui-input__copy ui-button", { "data-ui-field-copy": "" }, "button");
    const expandBtn = FakeElement.of("ui-input__expand ui-button", { "data-ui-field-expand": "" }, "button");
    const headerRow = FakeElement.of("ui-input__header-row").append(
        FakeElement.of("ui-input__header ui-text").append(FakeElement.of("ui-text__title", {}, "span")),
        FakeElement.of("ui-input__header-action").append(copyBtn, expandBtn)
    );
    const textarea = new FakeInput("text");
    textarea.classes.add("ui-text-area__field");
    textarea.attributes.set("data-ui-value-holder", "");
    textarea.value = "inline-value";
    const field = FakeElement.of("ui-text-area", { "data-ui-id": "11", "data-ui-field-expandable": "" }).append(headerRow, textarea);
    fakeDocument.body.append(field);

    writtenClipboard = null;
    copyBtn.dispatchEvent(new FakeEvent("click"));
    await new Promise(settle => setTimeout(settle, 0));

    assert.equal(writtenClipboard, "inline-value");
    assert.equal(shown.length, 1);

    // Expand into modal dialog: copy button moves to dialog header and still copies the live textarea value.
    let dialogOpen = false;
    const dialogs = {
        open: () => { dialogOpen = true; return true; },
        close: () => { dialogOpen = false; return true; },
        dismiss: () => { dialogOpen = false; return true; }
    };
    assert.equal(expandField(real(dialogs), real(field), real<ParentNode>(fakeDocument.body)), true);
    assert.equal(dialogOpen, true);

    textarea.value = "expanded-value";
    copyBtn.dispatchEvent(new FakeEvent("click"));
    await new Promise(settle => setTimeout(settle, 0));

    assert.equal(writtenClipboard, "expanded-value");
    assert.equal(shown.length, 2);

    // Silent copy skips toast.
    copyBtn.setAttribute("data-ui-field-copy-silent", "");
    textarea.value = "silent-value";
    copyBtn.dispatchEvent(new FakeEvent("click"));
    await new Promise(settle => setTimeout(settle, 0));

    assert.equal(writtenClipboard, "silent-value");
    assert.equal(shown.length, 2);
});
