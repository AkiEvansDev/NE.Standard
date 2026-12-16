using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using NE.Standard.UI.Desktop.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Desktop;

internal static class VisualQaAudit
{
    private const string StaticAuditScript = """
        (() => {
            const issues = [];
            const docWidth = document.documentElement.clientWidth;
            const docHeight = document.documentElement.clientHeight;

            document.documentElement.getAnimations({ subtree: true }).forEach(a => {
                try { a.finish(); } catch {}
            });

            const describeEl = (el) => {
                if (!el || el === document.body || el === document.documentElement)
                    return el?.tagName?.toLowerCase() || "unknown";
                const tag = el.tagName.toLowerCase();
                const id = el.id ? `#${el.id}` : "";
                const uiId = el.getAttribute("data-ui-id") ? `[data-ui-id='${el.getAttribute("data-ui-id")}']` : "";
                const cls = typeof el.className === "string" && el.className.trim()
                    ? "." + el.className.trim().split(/\s+/).slice(0, 3).join(".")
                    : "";
                const text = (el.textContent || "").trim().replace(/\s+/g, " ").slice(0, 28);
                const label = text ? ` "${text}"` : "";
                return `<${tag}${id}${uiId}${cls}>${label}`;
            };

            const isVisible = (el) => {
                if (!el || el.closest("[hidden], [aria-hidden='true'], template, .ui-expander:not([open]) > :not(.ui-expander__header), details:not([open]) > :not(summary)"))
                    return false;
                const rects = el.getClientRects();
                if (rects.length === 0)
                    return false;
                const style = getComputedStyle(el);
                if (style.visibility === "hidden" || style.display === "none" || parseFloat(style.opacity) === 0)
                    return false;
                const r = el.getBoundingClientRect();
                if (style.position === "absolute" && r.width <= 1.5 && r.height <= 1.5 && (style.overflowX === "hidden" || style.overflowX === "clip" || style.clipPath !== "none" || style.clip !== "auto"))
                    return false;
                return r.width > 0.5 && r.height > 0.5;
            };

            const isIntentionalScrollerX = (anc, style) => {
                const ox = style.overflowX;
                if (ox === "auto" || ox === "scroll")
                    return true;
                if (anc.hasAttribute("data-ui-overlay-scrollbars") || anc.classList.contains("ui-scroll-container") || anc.classList.contains("ui-table__scroll") || anc.classList.contains("ui-tabs__strip"))
                    return true;
                return style.getPropertyValue("--ui-overlay-thumb").trim() === "none";
            };

            const isIntentionalScrollerY = (anc, style) => {
                const oy = style.overflowY;
                if (oy === "auto" || oy === "scroll")
                    return true;
                if (anc.hasAttribute("data-ui-overlay-scrollbars") || anc.classList.contains("ui-scroll-container") || anc.classList.contains("ui-table__scroll") || anc.classList.contains("ui-select__list"))
                    return true;
                return style.getPropertyValue("--ui-overlay-thumb").trim() === "none";
            };

            const controlSelector = [
                ".ui-button", "button", "a[href]", "[role='button']", "[role='tab']", "[role='menuitem']",
                ".ui-input", ".ui-select", ".ui-checkbox", ".ui-switch", ".ui-radio-group__item",
                ".ui-badge", ".ui-breadcrumb", ".ui-expander__header", ".ui-tab-caption",
                ".ui-menu-item", ".ui-steps__item", ".ui-text-trigger__token", "[data-ui-id]"
            ].join(", ");

            const controls = [...document.querySelectorAll(controlSelector)].filter(isVisible);

            for (const ctrl of controls) {
                const rect = ctrl.getBoundingClientRect();
                const isHaloInput = (ctrl.classList.contains("ui-input--filled") || ctrl.classList.contains("ui-input--outline"))
                    && !ctrl.classList.contains("ui-input--no-focus-edge")
                    && !ctrl.classList.contains("ui-disabled");
                const targetBox = isHaloInput
                    ? (ctrl.querySelector(".ui-input__row, .ui-select__trigger, .ui-temporal-input__row, .ui-number-input__row, .ui-color-input__row") || ctrl).getBoundingClientRect()
                    : rect;
                const haloAllowance = isHaloInput ? 2.0 : 0.0;

                let stopX = false;
                let stopY = false;

                for (let anc = ctrl.parentElement; anc && anc !== document.body && anc !== document.documentElement; anc = anc.parentElement) {
                    const style = getComputedStyle(anc);
                    if (!stopX && isIntentionalScrollerX(anc, style))
                        stopX = true;
                    if (!stopY && isIntentionalScrollerY(anc, style))
                        stopY = true;
                    if (stopX && stopY)
                        break;

                    const ox = style.overflowX;
                    const oy = style.overflowY;
                    if (ox !== "clip" && ox !== "hidden" && oy !== "clip" && oy !== "hidden")
                        continue;

                    const ancRect = anc.getBoundingClientRect();
                    if (ancRect.width === 0 || ancRect.height === 0)
                        continue;

                    if (!stopX && (ox === "clip" || ox === "hidden")) {
                        const marginX = ox === "clip" ? (parseFloat(style.overflowClipMargin) || 0) : 0;
                        const clipLeft = ancRect.left - marginX;
                        const clipRight = ancRect.right + marginX;

                        if (rect.left < clipLeft - 0.5 || rect.right > clipRight + 0.5) {
                            issues.push(`[ancestor-clip-x] ${describeEl(ctrl)} rect=[${rect.left.toFixed(1)}..${rect.right.toFixed(1)}] clipped by ${describeEl(anc)} clip=[${clipLeft.toFixed(1)}..${clipRight.toFixed(1)}]`);
                            stopX = true;
                        } else if (haloAllowance > 0 && (targetBox.left - haloAllowance < clipLeft - 0.5 || targetBox.right + haloAllowance > clipRight + 0.5)) {
                            issues.push(`[halo-clip-x] ${describeEl(ctrl)} 2px focus halo clipped horizontally by ${describeEl(anc)}`);
                            stopX = true;
                        }
                    }

                    if (!stopY && (oy === "clip" || oy === "hidden")) {
                        const marginY = oy === "clip" ? (parseFloat(style.overflowClipMargin) || 0) : 0;
                        const clipTop = ancRect.top - marginY;
                        const clipBottom = ancRect.bottom + marginY;

                        if (rect.top < clipTop - 0.5 || rect.bottom > clipBottom + 0.5) {
                            issues.push(`[ancestor-clip-y] ${describeEl(ctrl)} rect=[${rect.top.toFixed(1)}..${rect.bottom.toFixed(1)}] clipped by ${describeEl(anc)} clip=[${clipTop.toFixed(1)}..${clipBottom.toFixed(1)}]`);
                            stopY = true;
                        } else if (haloAllowance > 0 && (targetBox.top - haloAllowance < clipTop - 0.5 || targetBox.bottom + haloAllowance > clipBottom + 0.5)) {
                            issues.push(`[halo-clip-y] ${describeEl(ctrl)} 2px focus halo clipped vertically by ${describeEl(anc)}`);
                            stopY = true;
                        }
                    }

                    if (stopX && stopY)
                        break;
                }

                if (!stopX && !ctrl.closest(".ui-table__scroll, .ui-scroll-container, [data-ui-overlay-scrollbars]")) {
                    if (rect.left < -0.5 || rect.right > docWidth + 0.5)
                        issues.push(`[viewport-bleed-x] ${describeEl(ctrl)} rect=[${rect.left.toFixed(1)}..${rect.right.toFixed(1)}] protrudes outside 0..${docWidth}`);
                }
            }

            const captionedRoots = [...document.querySelectorAll("[data-ui-id]:is([data-ui-text-title], [data-ui-text-icon], [data-ui-text-badge-icon], [data-ui-text-badge-title]):not([data-ui-field-expanded])")]
                .filter(el => isVisible(el) && !el.matches(".ui-image-input--shelf:not([data-ui-image-tiles])"));
            for (const root of captionedRoots) {
                const header = root.querySelector(":scope > .ui-input__header, :scope > .ui-input__header-row > .ui-input__header, :scope > :not([data-ui-id]) > .ui-input__header, :scope > :not([data-ui-id]) > .ui-input__header-row > .ui-input__header");
                if (!header)
                    continue;
                if (!isVisible(header)) {
                    issues.push(`[hidden-input-caption] ${describeEl(root)} carries caption attributes on root but .ui-input__header is hidden (display='${getComputedStyle(header).display}')`);
                    continue;
                }
                if (root.hasAttribute("data-ui-text-title")) {
                    const title = header.querySelector(":scope > .ui-text__body > .ui-text__header > .ui-text__title");
                    if (title && !isVisible(title))
                        issues.push(`[hidden-input-caption] ${describeEl(root)} carries data-ui-text-title but .ui-text__title is hidden`);
                }
            }

            const textHolders = [...document.querySelectorAll(".ui-button, button, .ui-badge, .ui-badge__title, .ui-tab-caption, [role='tab'], .ui-menu-item, .ui-text__title, .ui-input__header")].filter(isVisible);
            for (const el of textHolders) {
                const style = getComputedStyle(el);
                if (el.scrollWidth > el.clientWidth + 1.5) {
                    const isButtonOrTabOrBadge = el.matches(".ui-button, button, .ui-badge, .ui-badge__title, .ui-tab-caption, [role='tab']");
                    const hasEllipsis = style.textOverflow === "ellipsis";
                    if (isButtonOrTabOrBadge || !hasEllipsis)
                        issues.push(`[content-truncated-x] ${describeEl(el)} scrollWidth=${el.scrollWidth} > clientWidth=${el.clientWidth}`);
                }
                if ((style.overflowY === "hidden" || style.overflowY === "clip") && el.scrollHeight > el.clientHeight + 2 && style.webkitLineClamp === "none")
                    issues.push(`[content-truncated-y] ${describeEl(el)} scrollHeight=${el.scrollHeight} > clientHeight=${el.clientHeight}`);
            }

            const singleLineButtons = [...document.querySelectorAll(".ui-button, .ui-menu-item, .ui-tab-caption")].filter(el => isVisible(el) && !el.hasAttribute("data-ui-text-description") && !el.closest(".ui-menu--rail"));
            for (const btn of singleLineButtons) {
                const hasDesc = btn.querySelector(".ui-text__description");
                if (hasDesc && isVisible(hasDesc))
                    continue;

                const mainBox = btn.querySelector(":scope > .ui-split-button__main") || btn;
                const rect = mainBox.getBoundingClientRect();
                const centerY = rect.top + rect.height / 2;
                const centerX = rect.left + rect.width / 2;

                const content = mainBox.querySelector(":scope > .ui-button__content") || mainBox;
                const parts = [...content.querySelectorAll(":scope > .ui-text__icon, :scope > .ui-text > .ui-text__icon, :scope > .ui-text__body > .ui-text__header > .ui-text__title, :scope > .ui-text > .ui-text__body > .ui-text__header > .ui-text__title, :scope > .ui-badge, :scope > .ui-text__body > .ui-text__header > .ui-badge")].filter(p => {
                    if (!isVisible(p))
                        return false;
                    const pos = getComputedStyle(p).position;
                    return pos !== "absolute" && pos !== "fixed";
                });

                for (const part of parts) {
                    const pRect = part.getBoundingClientRect();
                    const pCenterY = pRect.top + pRect.height / 2;
                    if (Math.abs(pCenterY - centerY) > 1.0)
                        issues.push(`[align-center-y] ${describeEl(btn)} part ${describeEl(part)} diff=${Math.abs(pCenterY - centerY).toFixed(2)}px`);
                }

                const isIconOnly = btn.classList.contains("ui-button")
                    && btn.hasAttribute("data-ui-text-icon")
                    && !btn.hasAttribute("data-ui-text-title")
                    && !btn.hasAttribute("data-ui-text-badge-icon")
                    && !btn.hasAttribute("data-ui-text-badge-title");
                if (isIconOnly) {
                    const icon = content.querySelector(":scope > .ui-text__icon");
                    if (icon && isVisible(icon)) {
                        const iRect = icon.getBoundingClientRect();
                        const iCenterX = iRect.left + iRect.width / 2;
                        if (Math.abs(iCenterX - centerX) > 1.0)
                            issues.push(`[align-center-x] Icon-only ${describeEl(btn)} diff=${Math.abs(iCenterX - centerX).toFixed(2)}px`);
                    }
                }
            }

            const rows = [...document.querySelectorAll(".ui-container, .ui-stack-panel--horizontal")].filter(isVisible);
            for (const row of rows) {
                const children = [...row.children].filter(isVisible);
                if (children.length < 2)
                    continue;

                const captionedFields = children.filter(c => {
                    const header = c.querySelector(":scope > .ui-input__header, :scope > .ui-input__header-row, :scope > .ui-select__header, :scope > .ui-temporal-input__header");
                    const box = c.querySelector(":scope > .ui-input__row, :scope > .ui-select__trigger, :scope > .ui-temporal-input__row, :scope > .ui-number-input__row");
                    return header && box && isVisible(header) && isVisible(box);
                });
                const buttons = children.filter(c => c.classList.contains("ui-button") || c.tagName === "BUTTON");

                for (const field of captionedFields) {
                    const fRect = field.getBoundingClientRect();
                    const box = field.querySelector(":scope > .ui-input__row, :scope > .ui-select__trigger, :scope > .ui-temporal-input__row, :scope > .ui-number-input__row");
                    const boxRect = box.getBoundingClientRect();
                    const boxCenterY = boxRect.top + boxRect.height / 2;

                    for (const btn of buttons) {
                        const bRect = btn.getBoundingClientRect();
                        if (bRect.bottom < fRect.top || bRect.top > fRect.bottom)
                            continue;
                        if (Math.abs(bRect.left - fRect.right) > 48 && Math.abs(fRect.left - bRect.right) > 48)
                            continue;

                        const btnCenterY = bRect.top + bRect.height / 2;
                        if (Math.abs(btnCenterY - boxCenterY) > 1.5 && Math.abs(bRect.bottom - boxRect.bottom) > 1.5)
                            issues.push(`[row-field-button-align] ${describeEl(btn)} vs ${describeEl(field)}`);
                    }
                }
            }

            const pressableSelector = [
                ".ui-button:not(.ui-split-button):not(.ui-disabled):not(.ui-loading)",
                ".ui-split-button:not(.ui-disabled):not(.ui-loading) > .ui-split-button__main",
                ".ui-split-button:not(.ui-disabled):not(.ui-loading) > .ui-split-button__toggle",
                "button:not(:disabled):not(.ui-disabled):not(.ui-loading)",
                "a[href]:not(.ui-disabled)",
                ".ui-menu-item:not(.ui-disabled)",
                ".ui-tab-caption:not(.ui-disabled)",
                ".ui-breadcrumb:not(.ui-disabled):not([aria-current='page'])",
                ".ui-expander:not(.ui-disabled) > .ui-expander__header",
                ".ui-surface--clickable:not(.ui-disabled)",
                ".ui-select:not(.ui-disabled):not(.ui-readonly) > .ui-select__trigger",
                ".ui-checkbox:not(.ui-disabled):not(.ui-readonly)",
                ".ui-switch:not(.ui-disabled):not(.ui-readonly)"
            ].join(", ");

            for (const el of [...document.querySelectorAll(pressableSelector)].filter(isVisible)) {
                if (el.closest(".ui-disabled, .ui-loading, .ui-readonly, [disabled], [aria-disabled='true']"))
                    continue;
                const cursor = getComputedStyle(el).cursor;
                if (cursor !== "pointer")
                    issues.push(`[interactive-cursor] ${describeEl(el)} cursor='${cursor}'`);
            }

            const hoverSelector = [
                ".ui-button:not(.ui-split-button):not(.ui-disabled):not(.ui-loading)",
                ".ui-split-button:not([data-ui-split-mode='menu']):not(.ui-disabled):not(.ui-loading) > .ui-split-button__main",
                ".ui-split-button:not([data-ui-split-mode='menu']):not(.ui-disabled):not(.ui-loading) > .ui-split-button__toggle",
                ".ui-split-button[data-ui-split-mode='menu']:not(.ui-disabled):not(.ui-loading)",
                "button:not(:disabled):not(.ui-disabled):not(.ui-loading):not(.ui-language-switcher__trigger):not(.ui-split-button__main):not(.ui-split-button__toggle)",
                "a[href]:not(.ui-disabled)",
                ".ui-menu-item:not(.ui-disabled)",
                ".ui-tab-caption:not(.ui-disabled)",
                ".ui-breadcrumb:not(.ui-disabled):not([aria-current='page'])",
                ".ui-expander:not(.ui-disabled) > .ui-expander__header",
                ".ui-surface--clickable:not(.ui-disabled)",
                ".ui-input--ghost:not(.ui-disabled):not(.ui-readonly) .ui-input__row",
                ".ui-input--ghost:not(.ui-disabled):not(.ui-readonly) > .ui-select__trigger"
            ].join(", ");

            const snapshotStyle = (el) => {
                const s = getComputedStyle(el);
                const before = getComputedStyle(el, "::before");
                const after = getComputedStyle(el, "::after");
                const textEl = el.querySelector(".ui-text__title, .ui-text");
                const iconEl = el.querySelector(".ui-text__icon");
                const textColor = textEl ? getComputedStyle(textEl).color : "";
                const iconColor = iconEl ? getComputedStyle(iconEl).color : "";
                const childCue = [...el.querySelectorAll(".ui-image-input__edit, .ui-image-input__placeholder, .ui-image-input__pick")]
                    .map(c => { const cs = getComputedStyle(c); return cs.opacity + "|" + cs.color + "|" + cs.backgroundColor; })
                    .join(";");
                const r = el.getBoundingClientRect();
                return {
                    bg: s.backgroundColor,
                    bgImg: s.backgroundImage,
                    color: s.color,
                    filter: s.filter,
                    shadow: s.boxShadow,
                    border: s.borderColor,
                    decor: s.textDecorationColor + "|" + s.textDecorationLine,
                    opacity: s.opacity,
                    cursor: s.cursor,
                    beforeBg: before.backgroundColor + "|" + before.opacity + "|" + before.transform,
                    afterBg: after.backgroundColor + "|" + after.opacity + "|" + after.transform,
                    textColor,
                    iconColor,
                    childCue,
                    hasSyncIconTitle: Boolean(textEl && iconEl && isVisible(textEl) && isVisible(iconEl) && textColor === iconColor),
                    width: r.width,
                    height: r.height
                };
            };

            const targets = [];
            const candidates = [...document.querySelectorAll(hoverSelector)].filter(isVisible);
            for (const [idx, el] of candidates.entries()) {
                if (el.closest(".ui-disabled, .ui-loading, .ui-readonly, [disabled], [aria-disabled='true']"))
                    continue;
                if (el.matches("[data-ui-selected], [aria-selected='true'], [aria-current='page'], .ui-tab-caption--selected, .ui-menu-item--selected, .ui-menu-item--current, .ui-button[data-ui-value-kind='pressed'][aria-pressed='true']:not([data-ui-drawer-pin])")
                    || el.closest(".ui-button-group__item[data-ui-selected]"))
                    continue;

                const r = el.getBoundingClientRect();
                const cx = r.left + r.width / 2;
                const cy = r.top + r.height / 2;
                if (cx < 2 || cy < 2 || cx > docWidth - 2 || cy > docHeight - 2)
                    continue;

                const hit = document.elementFromPoint(cx, cy);
                if (!hit)
                    continue;
                if (!el.contains(hit) && !hit.contains(el)) {
                    if (!hit.closest("[popover], .ui-dialog, .ui-toast, .ui-tooltip"))
                        issues.push(`[hit-test-occluded] ${describeEl(el)} covered by ${describeEl(hit)}`);
                    continue;
                }

                const probeId = `vqa-${idx}`;
                el.setAttribute("data-vqa-probe", probeId);
                targets.push({ probeId, desc: describeEl(el), cx, cy, rest: snapshotStyle(el) });
                if (targets.length >= 48)
                    break;
            }

            window.__vqaTargets = Object.fromEntries(targets.map(t => [t.probeId, t]));
            return {
                viewport: { width: docWidth, height: docHeight },
                checkedControls: controls.length,
                issues,
                targetIds: targets.map(t => ({ probeId: t.probeId, cx: t.cx, cy: t.cy }))
            };
        })()
        """;

    public static async Task AssertRouteCleanAsync(DesktopShellControl shell, string route, int width, int height)
    {
        CoreWebView2 core = shell.WebView.CoreWebView2;

        var metricsJson = string.Create(
            CultureInfo.InvariantCulture,
            $$"""{"width":{{width}},"height":{{height}},"deviceScaleFactor":1,"mobile":false}"""
        );
        _ = await core.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride", metricsJson);
        await Task.Delay(120);

        // Force a real paint & layout pass and park pointer at (0, 0).
        _ = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", "{}");
        await MoveMouseAsync(core, 0, 0);

        var staticJson = await shell.ExecuteScriptAsync(StaticAuditScript);
        List<string> allIssues = [];

        using (JsonDocument doc = JsonDocument.Parse(staticJson))
        {
            JsonElement root = doc.RootElement;
            foreach (JsonElement issue in root.GetProperty("issues").EnumerateArray())
            {
                var message = issue.GetString();
                if (!string.IsNullOrEmpty(message))
                    allIssues.Add(message);
            }

            foreach (JsonElement target in root.GetProperty("targetIds").EnumerateArray())
            {
                var probeId = target.GetProperty("probeId").GetString()!;
                var cx = target.GetProperty("cx").GetDouble();
                var cy = target.GetProperty("cy").GetDouble();

                await MoveMouseAsync(core, cx, cy);
                var hoverProblemsJson = await shell.ExecuteScriptAsync(BuildHoverCheckScript(probeId));
                using JsonDocument hoverDoc = JsonDocument.Parse(hoverProblemsJson);
                if (hoverDoc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement problem in hoverDoc.RootElement.EnumerateArray())
                    {
                        var text = problem.GetString();
                        if (!string.IsNullOrEmpty(text))
                            allIssues.Add(text);
                    }
                }
            }
        }

        _ = await shell.ExecuteScriptAsync(
            """
            (() => {
                for (const el of document.querySelectorAll("[data-vqa-probe]"))
                    el.removeAttribute("data-vqa-probe");
                delete window.__vqaTargets;
                return true;
            })()
            """
        );
        await MoveMouseAsync(core, 0, 0);
        _ = await core.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride", "{}");

        Assert.True(allIssues.Count == 0, $"Visual QA failed on '{route}' at {width}x{height}:\n" + string.Join('\n', allIssues));
    }

    private static async Task MoveMouseAsync(CoreWebView2 core, double x, double y)
    {
        var payload = string.Create(
            CultureInfo.InvariantCulture,
            $$"""{"type":"mouseMoved","x":{{x:F2}},"y":{{y:F2}}}"""
        );
        _ = await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", payload);
    }

    private static string BuildHoverCheckScript(string probeId)
        => string.Create(
            CultureInfo.InvariantCulture,
            $$"""
            (() => {
                const t = window.__vqaTargets?.[{{JsonSerializer.Serialize(probeId)}}];
                const el = document.querySelector(`[data-vqa-probe={{JsonSerializer.Serialize(probeId)}}]`);
                if (!t || !el)
                    return [];
                el.getAnimations({ subtree: true }).forEach(a => {
                    try { a.finish(); } catch {}
                });
                const s = getComputedStyle(el);
                const before = getComputedStyle(el, "::before");
                const after = getComputedStyle(el, "::after");
                const textEl = el.querySelector(".ui-text__title, .ui-text");
                const iconEl = el.querySelector(".ui-text__icon");
                const textColor = textEl ? getComputedStyle(textEl).color : "";
                const iconColor = iconEl ? getComputedStyle(iconEl).color : "";
                const childCue = [...el.querySelectorAll(".ui-image-input__edit, .ui-image-input__placeholder, .ui-image-input__pick")]
                    .map(c => { const cs = getComputedStyle(c); return cs.opacity + "|" + cs.color + "|" + cs.backgroundColor; })
                    .join(";");
                const r = el.getBoundingClientRect();
                const hov = {
                    bg: s.backgroundColor,
                    bgImg: s.backgroundImage,
                    color: s.color,
                    filter: s.filter,
                    shadow: s.boxShadow,
                    border: s.borderColor,
                    decor: s.textDecorationColor + "|" + s.textDecorationLine,
                    opacity: s.opacity,
                    cursor: s.cursor,
                    beforeBg: before.backgroundColor + "|" + before.opacity + "|" + before.transform,
                    afterBg: after.backgroundColor + "|" + after.opacity + "|" + after.transform,
                    textColor,
                    iconColor,
                    childCue,
                    width: r.width,
                    height: r.height
                };
                const problems = [];
                if (hov.cursor !== "pointer" && !el.classList.contains("ui-input__row"))
                    problems.push(`[hover-cursor] ${t.desc} cursor='${hov.cursor}'`);
                const visualChanged =
                    hov.bg !== t.rest.bg ||
                    hov.bgImg !== t.rest.bgImg ||
                    hov.color !== t.rest.color ||
                    hov.filter !== t.rest.filter ||
                    hov.shadow !== t.rest.shadow ||
                    hov.border !== t.rest.border ||
                    hov.decor !== t.rest.decor ||
                    hov.opacity !== t.rest.opacity ||
                    hov.beforeBg !== t.rest.beforeBg ||
                    hov.afterBg !== t.rest.afterBg ||
                    hov.textColor !== t.rest.textColor ||
                    hov.iconColor !== t.rest.iconColor ||
                    hov.childCue !== t.rest.childCue;
                if (!visualChanged)
                    problems.push(`[missing-hover-visual] ${t.desc} zero hover change`);
                if (t.rest.hasSyncIconTitle && hov.textColor !== hov.iconColor)
                    problems.push(`[hover-icon-title-desync] ${t.desc} icon='${hov.iconColor}' vs title='${hov.textColor}'`);
                if (Math.abs(hov.width - t.rest.width) > 0.5 || Math.abs(hov.height - t.rest.height) > 0.5)
                    problems.push(`[hover-layout-shift] ${t.desc} shifted from ${t.rest.width.toFixed(1)}x${t.rest.height.toFixed(1)} to ${hov.width.toFixed(1)}x${hov.height.toFixed(1)}`);
                return problems;
            })()
            """
        );
}
