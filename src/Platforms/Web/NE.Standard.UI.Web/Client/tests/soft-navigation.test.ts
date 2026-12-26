import assert from "node:assert/strict";
import test from "node:test";
import {
    ComponentNameAttribute, ConnectionAttribute, FormsHolderAttribute, HydrationAttribute, KeyboardUpAttribute,
    MetadataAttribute, NotificationHostClass, PageTemporalAttribute, RegionAttribute, RootAttribute, StringsAttribute,
    ThemeColorsAttribute, ThemeStylesheetAttribute
} from "../src/addressing/dom-attributes.ts";
import { FakeElement, real } from "./fake-dom.ts";

Object.assign(globalThis, { window: {} });

const { setLogLevel } = await import("../src/metadata/logger.ts");
const { exposeGlobalApi, installGlobalApi } = await import("../src/runtime/global-api.ts");
const {
    ClientWindowHeader, SessionIssuedHeader, SoftNavigationHeader, captureSideScroll, isSoftNavigableUrl,
    restoreSideScroll, swapDocumentBody, syncDocumentHeadAsync
} = await import("../src/runtime/soft-navigation-dom.ts");
type WebUIRuntime = import("../src/runtime/web-ui-runtime.ts").WebUIRuntime;

setLogLevel("silent");

type ShellTestDocument = {
    readonly documentElement: FakeElement;
    readonly head: FakeElement;
    readonly body: FakeElement;
    title: string;
    readonly location: { readonly origin: string };
    createElement(tagName: string): FakeElement;
    importNode(node: FakeElement): FakeElement;
    querySelector(selector: string): FakeElement | null;
    querySelectorAll(selector: string): FakeElement[];
};

function createFakeShellDocument(origin: string, uiJsQuery = "?v=1"): {
    readonly doc: ShellTestDocument;
    readonly head: FakeElement;
    readonly body: FakeElement;
} {
    const documentElement = new FakeElement("html");
    const head = new FakeElement("head");
    const body = new FakeElement("body");

    documentElement.append(head, body);
    const doc: ShellTestDocument = {
        documentElement,
        head,
        body,
        title: "Home",
        location: { origin },
        createElement: (tagName: string) => new FakeElement(tagName),
        importNode: (node: FakeElement) => cloneFakeElement(node),
        querySelector: (selector: string) => documentElement.querySelector(selector),
        querySelectorAll: (selector: string) => documentElement.querySelectorAll(selector)
    };
    Object.assign(head, { ownerDocument: doc });
    Object.assign(body, { ownerDocument: doc });

    const themeLink = doc.createElement("link");
    themeLink.setAttribute("rel", "stylesheet");
    themeLink.setAttribute("href", "/_ne/css/theme.css?v=t1");
    themeLink.setAttribute(ThemeStylesheetAttribute, "");
    head.append(themeLink);

    const coreCss = doc.createElement("link");
    coreCss.setAttribute("rel", "stylesheet");
    coreCss.setAttribute("href", `/_ne/css/ui.css${uiJsQuery}`);
    head.append(coreCss);

    const widthStyle = doc.createElement("style");
    widthStyle.textContent = ":root{--ui-notification-width:360px}";
    head.append(widthStyle);

    const rootForm = doc.createElement("form");
    rootForm.setAttribute("id", RootAttribute.slice(5));
    rootForm.setAttribute(RootAttribute, "");
    body.append(rootForm);

    const coreJs = doc.createElement("script");
    coreJs.setAttribute("type", "module");
    coreJs.setAttribute("src", `/_ne/js/ui.js${uiJsQuery}`);
    body.append(coreJs);

    return { doc, head, body };
}

function cloneFakeElement(source: FakeElement): FakeElement {
    const copy = new FakeElement(source.tagName.toLowerCase());
    copy.className = source.className;

    for (const [name, value] of source.attributes)
        copy.setAttribute(name, value);

    if (source.children.length === 0) {
        copy.textContent = source.textContent;
        return copy;
    }

    for (const child of source.children)
        copy.append(cloneFakeElement(child));

    return copy;
}

test("soft navigation headers are exported cleanly", () => {
    assert.equal(SoftNavigationHeader, "X-NE-Navigation");
    assert.equal(ClientWindowHeader, "X-NE-Window");
    assert.equal(SessionIssuedHeader, "X-NE-Session-Issued");
});

test("isSoftNavigableUrl accepts same-origin cross-route links and rejects same-route, system, or external URLs", () => {
    const current = { href: "https://app.example/items?page=1", origin: "https://app.example", pathname: "/items" };

    assert.equal(isSoftNavigableUrl("/settings?tab=security#keys", current)?.pathname, "/settings");
    assert.equal(isSoftNavigableUrl("https://app.example/dashboard", current)?.pathname, "/dashboard");

    // Same route stays on in-place identity / reload paths.
    assert.equal(isSoftNavigableUrl("/items?page=2", current), null);
    assert.equal(isSoftNavigableUrl("/items#top", current), null);

    // System endpoints and external origins must use browser navigation.
    assert.equal(isSoftNavigableUrl("/_ne/files/download/123", current), null);
    assert.equal(isSoftNavigableUrl("https://other.example/settings", current), null);
    assert.equal(isSoftNavigableUrl("//other.example/settings", current), null);
    assert.equal(isSoftNavigableUrl("mailto:user@example.com", current), null);
});

test("captureSideScroll and restoreSideScroll preserve scrollTop on named side-drawer containers and nested scrollers", () => {
    const root = new FakeElement("form");
    const leftSide = new FakeElement("div");
    leftSide.setAttribute(RegionAttribute, "left-side");

    const sidebar = new FakeElement("div");
    sidebar.setAttribute(ComponentNameAttribute, "main-nav");
    const navScroller = new FakeElement("div");
    const forbidReflow = (): never => {
        throw new Error("layout box dimensions should not be queried during side-scroll capture or restore");
    };
    Object.defineProperty(navScroller, "scrollHeight", { get: forbidReflow, configurable: true });
    Object.defineProperty(navScroller, "clientHeight", { get: forbidReflow, configurable: true });
    Object.defineProperty(navScroller, "scrollWidth", { get: forbidReflow, configurable: true });
    Object.defineProperty(navScroller, "clientWidth", { get: forbidReflow, configurable: true });
    navScroller.scrollTop = 184;
    sidebar.append(navScroller);
    leftSide.append(sidebar);
    root.append(leftSide);

    const saved = captureSideScroll(root as unknown as ParentNode);

    const nextRoot = new FakeElement("form");
    const nextLeft = new FakeElement("div");
    nextLeft.setAttribute(RegionAttribute, "left-side");
    const nextSidebar = new FakeElement("div");
    nextSidebar.setAttribute(ComponentNameAttribute, "main-nav");
    const nextScroller = new FakeElement("div");
    Object.defineProperty(nextScroller, "scrollHeight", { get: forbidReflow, configurable: true });
    Object.defineProperty(nextScroller, "clientHeight", { get: forbidReflow, configurable: true });
    Object.defineProperty(nextScroller, "scrollWidth", { get: forbidReflow, configurable: true });
    Object.defineProperty(nextScroller, "clientWidth", { get: forbidReflow, configurable: true });
    nextSidebar.append(nextScroller);
    nextLeft.append(nextSidebar);
    nextRoot.append(nextLeft);

    restoreSideScroll(nextRoot as unknown as ParentNode, saved);
    assert.equal(nextScroller.scrollTop, 184);
});

test("syncDocumentHeadAsync imports newly needed add-on modules and rejects mismatched core asset versions", async () => {
    const { doc: currentDoc } = createFakeShellDocument("https://app.example", "?v=1");
    const { doc: mismatchedDoc } = createFakeShellDocument("https://app.example", "?v=2");
    const loadedModules = new Set<string>(["https://app.example/_ne/js/ui.js?v=1"]);
    const imported: string[] = [];

    const mismatchOk = await syncDocumentHeadAsync(
        currentDoc as unknown as Document,
        mismatchedDoc as unknown as Document,
        loadedModules,
        async href => { imported.push(href); }
    );
    assert.equal(mismatchOk, false);
    assert.equal(imported.length, 0);

    const { doc: nextDoc, head: nextHead, body: nextBody } = createFakeShellDocument("https://app.example", "?v=1");
    nextDoc.title = "Data Grid";
    const colorsStyle = nextDoc.createElement("style");
    colorsStyle.setAttribute(ThemeColorsAttribute, "");
    colorsStyle.textContent = ":root{--ui-color-primary:#006e64}";
    nextHead.append(colorsStyle);

    const temporalScript = nextDoc.createElement("script");
    temporalScript.setAttribute("type", "application/json");
    temporalScript.setAttribute(PageTemporalAttribute, "");
    temporalScript.textContent = "{\"am\":\"AM\"}";
    nextHead.append(temporalScript);

    const addonJs = nextDoc.createElement("script");
    addonJs.setAttribute("type", "module");
    addonJs.setAttribute("src", "/_ne/addons/datagrid.js?v=dg1");
    nextBody.append(addonJs);

    const syncOk = await syncDocumentHeadAsync(
        currentDoc as unknown as Document,
        nextDoc as unknown as Document,
        loadedModules,
        async href => { imported.push(href); }
    );
    assert.equal(syncOk, true);
    assert.deepEqual(imported, ["https://app.example/_ne/addons/datagrid.js?v=dg1"]);
    assert.equal((currentDoc as unknown as { title: string }).title, "Data Grid");
    assert.equal(currentDoc.head.querySelector(`style[${ThemeColorsAttribute}]`)?.textContent, ":root{--ui-color-primary:#006e64}");
    assert.equal(currentDoc.head.querySelector(`script[${PageTemporalAttribute}]`)?.textContent, "{\"am\":\"AM\"}");
});

test("syncDocumentHeadAsync rolls back newly appended link tags and returns false when a stylesheet fails to load", async () => {
    const { doc: currentDoc, head: currentHead } = createFakeShellDocument("https://app.example", "?v=1");
    const { doc: nextDoc, head: nextHead } = createFakeShellDocument("https://app.example", "?v=1");
    const addonCss = nextDoc.createElement("link");
    addonCss.setAttribute("rel", "stylesheet");
    addonCss.setAttribute("href", "/_ne/addons/broken.css?v=1");
    nextHead.append(addonCss);

    const originalCreateElement = currentDoc.createElement;
    const createdLinks: FakeElement[] = [];
    currentDoc.createElement = (tagName: string): FakeElement => {
        const element = originalCreateElement(tagName);
        if (tagName === "link")
            createdLinks.push(element);
        return element;
    };

    const headBefore = currentHead.children.length;
    const pending = syncDocumentHeadAsync(
        currentDoc as unknown as Document,
        nextDoc as unknown as Document,
        new Set<string>(["https://app.example/_ne/js/ui.js?v=1"]),
        async () => undefined
    );

    assert.equal(createdLinks.length, 1);
    createdLinks[0].dispatchEvent(real<Event>(new Event("error")));

    const ok = await pending;
    assert.equal(ok, false);
    assert.equal(currentHead.children.length, headBefore);
    assert.equal(currentHead.querySelector("link[href*='broken.css']"), null);
});

test("swapDocumentBody updates root, forms, metadata, strings, hydration, and preserves live connection state on html", () => {
    const { doc: currentDoc, body: currentBody } = createFakeShellDocument("https://app.example");
    currentDoc.documentElement.setAttribute(ConnectionAttribute, "reconnecting");
    currentDoc.documentElement.setAttribute(KeyboardUpAttribute, "");
    currentDoc.documentElement.setAttribute("lang", "en");

    const toastHost = currentDoc.createElement("div");
    toastHost.className = NotificationHostClass;
    toastHost.append(currentDoc.createElement("div"));
    currentBody.append(toastHost);

    const { doc: nextDoc, body: nextBody } = createFakeShellDocument("https://app.example");
    nextDoc.documentElement.setAttribute("lang", "ru");
    const nextRoot = nextDoc.querySelector(`form[${RootAttribute}]`)!;
    const marker = nextDoc.createElement("span");
    marker.textContent = "route-b";
    nextRoot.append(marker);

    const forms = nextDoc.createElement("div");
    forms.setAttribute(FormsHolderAttribute, "");
    nextBody.append(forms);

    for (const [attr, json] of [
        [MetadataAttribute, "{\"bindings\":[]}"],
        [StringsAttribute, "{\"ok\":\"OK\"}"],
        [HydrationAttribute, "{\"pageId\":\"p2\"}"]
    ] as const) {
        const script = nextDoc.createElement("script");
        script.setAttribute("type", "application/json");
        script.setAttribute(attr, "");
        script.textContent = json;
        nextBody.append(script);
    }

    assert.equal(swapDocumentBody(currentDoc as unknown as Document, nextDoc as unknown as Document), true);
    assert.equal(currentDoc.documentElement.getAttribute("lang"), "ru");
    assert.equal(currentDoc.documentElement.getAttribute(ConnectionAttribute), "reconnecting");
    assert.equal(currentDoc.documentElement.hasAttribute(KeyboardUpAttribute), true);
    assert.equal(toastHost.children.length, 0);
    assert.equal(currentDoc.querySelector(`form[${RootAttribute}] span`)?.textContent, "route-b");
    assert.notEqual(currentDoc.body.querySelector(`[${FormsHolderAttribute}]`), null);
    assert.equal(currentDoc.body.querySelector(`script[${HydrationAttribute}]`)?.textContent, "{\"pageId\":\"p2\"}");
});

test("swapDocumentBody runs the pre-paint pass so query-addressed tabs are pre-selected before mount", () => {
    const { doc: currentDoc } = createFakeShellDocument("https://app.example");
    const { doc: nextDoc } = createFakeShellDocument("https://app.example");
    const nextRoot = nextDoc.querySelector(`form[${RootAttribute}]`)!;
    const tabs = nextDoc.createElement("div");

    tabs.className = "ui-tabs";
    tabs.setAttribute("data-ui-address-key", "tab");
    tabs.setAttribute("data-ui-tabs-selected", "first");

    const firstCaption = nextDoc.createElement("button");
    firstCaption.className = "ui-tab-caption ui-tab-caption--selected";
    firstCaption.setAttribute("data-ui-tab-key", "first");
    firstCaption.setAttribute("aria-selected", "true");

    const secondCaption = nextDoc.createElement("button");
    secondCaption.className = "ui-tab-caption";
    secondCaption.setAttribute("data-ui-tab-key", "second");
    secondCaption.setAttribute("aria-selected", "false");

    const firstPage = nextDoc.createElement("div");
    firstPage.setAttribute("data-ui-tab-page", "first");
    const secondPage = nextDoc.createElement("div");
    secondPage.setAttribute("data-ui-tab-page", "second");
    secondPage.hidden = true;

    tabs.append(firstCaption, secondCaption, firstPage, secondPage);
    nextRoot.append(tabs);

    assert.equal(swapDocumentBody(currentDoc as unknown as Document, nextDoc as unknown as Document, "?tab=second"), true);

    const mountedTabs = currentDoc.querySelector(".ui-tabs")!;
    assert.equal(mountedTabs.getAttribute("data-ui-tabs-selected"), "second");
    assert.equal(currentDoc.querySelector("[data-ui-tab-page=\"first\"]")?.hidden, true);
    assert.equal(currentDoc.querySelector("[data-ui-tab-page=\"second\"]")?.hidden, false);
});

test("exposeGlobalApi replays loaded add-on registrations onto subsequent soft-navigated runtimes", () => {
    Object.assign(globalThis, { window: {} });
    const api = installGlobalApi();
    const firstLog: string[] = [];
    const secondLog: string[] = [];

    const makeRuntime = (log: string[], types: readonly string[]): WebUIRuntime => ({
        addConverter: (reg: { name: string }) => log.push(`converter:${reg.name}`),
        addEngine: (_start: unknown, options?: { readonly componentTypes?: readonly string[] }) => {
            if (options?.componentTypes === undefined || options.componentTypes.some(type => types.includes(type)))
                log.push(`engine:${options?.componentTypes?.join(",") ?? "*"}`);
        }
    } as unknown as WebUIRuntime);

    api.registerEngine(() => undefined);
    api.registerEngine(() => undefined, { componentTypes: ["charts.line"] });
    api.registerConverter("custom", v => v);

    const first = makeRuntime(firstLog, ["standard.button", "charts.line"]);
    exposeGlobalApi(first);
    exposeGlobalApi(first);
    assert.deepEqual(firstLog, ["converter:custom", "engine:*", "engine:charts.line"]);

    const second = makeRuntime(secondLog, ["standard.button"]);
    exposeGlobalApi(second);
    assert.deepEqual(secondLog, ["converter:custom", "engine:*"]);
});
