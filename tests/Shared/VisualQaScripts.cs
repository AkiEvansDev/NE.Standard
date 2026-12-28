using System;
using System.Globalization;
using System.Text.Json;

namespace NE.Test.Standard.UI.Shared;

/// <summary>
/// Canonical DOM geometry, overflow/clipping, 2D camera viewport, alignment, and live pointer <c>:hover</c> audit scripts shared across
/// Playwright (<c>NE.Test.DemoApp.Web</c>), Desktop WebView2 (<c>NE.Test.Standard.UI.Desktop</c>), and the <c>visual-qa</c> skill.
/// </summary>
internal static class VisualQaScripts
{
    private const string AuditCoreDeclarations = """
        const issues = [];
        const docWidth = document.documentElement.clientWidth;
        const docHeight = document.documentElement.clientHeight;
        const CameraSceneSelector = ".ui-graph__scene, [data-ui-camera-scene]";
        const CameraViewportSelector = ".ui-graph__viewport, [data-ui-camera-viewport]";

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
            if (el.getClientRects().length === 0)
                return false;
            const s = getComputedStyle(el);
            if (s.visibility === "hidden" || s.display === "none" || parseFloat(s.opacity) === 0)
                return false;
            const r = el.getBoundingClientRect();
            if (s.position === "absolute" && r.width <= 1.5 && r.height <= 1.5 && (s.overflowX === "hidden" || s.overflowX === "clip" || s.clipPath !== "none" || s.clip !== "auto"))
                return false;
            return r.width > 0.5 && r.height > 0.5;
        };

        const isScrollerX = (anc, s) =>
            s.overflowX === "auto"
            || s.overflowX === "scroll"
            || anc.hasAttribute("data-ui-overlay-scrollbars")
            || anc.classList.contains("ui-scroll-container")
            || anc.classList.contains("ui-scroll")
            || anc.classList.contains("ui-table__scroll")
            || anc.classList.contains("ui-tabs__strip")
            || s.getPropertyValue("--ui-overlay-thumb").trim() === "none";

        const isScrollerY = (anc, s) =>
            s.overflowY === "auto"
            || s.overflowY === "scroll"
            || anc.hasAttribute("data-ui-overlay-scrollbars")
            || anc.classList.contains("ui-scroll-container")
            || anc.classList.contains("ui-scroll")
            || anc.classList.contains("ui-table__scroll")
            || anc.classList.contains("ui-select__list")
            || s.getPropertyValue("--ui-overlay-thumb").trim() === "none";

        const isDisabledOrReadOnlyControl = (el) => {
            if (el.closest("[inert], .ui-disabled, .ui-loading, [disabled], [aria-disabled='true']"))
                return true;
            const readOnlyHost = el.closest(".ui-readonly");
            return Boolean(readOnlyHost && (!readOnlyHost.classList.contains("ui-graph") || el.closest(".ui-graph__editor")));
        };

        // 1. Ancestor overflow:clip / overflow:hidden clipping + 2px focus-halo clearance + 2D camera viewport boundary.
        const controlSelector = [
            ".ui-button", "button", "a[href]", "[role='button']", "[role='tab']", "[role='menuitem']",
            ".ui-input", ".ui-select", ".ui-checkbox", ".ui-switch", ".ui-radio-group__item",
            ".ui-badge", ".ui-breadcrumb", ".ui-expander__header", ".ui-tab-caption",
            ".ui-menu-item", ".ui-steps__item", ".ui-text-trigger__token", "[data-ui-id]"
        ].join(", ");

        const controls = [...document.querySelectorAll(controlSelector)].filter(isVisible);

        for (const ctrl of controls) {
            const rect = ctrl.getBoundingClientRect();
            const isHalo = (ctrl.classList.contains("ui-input--filled") || ctrl.classList.contains("ui-input--outline"))
                && !ctrl.classList.contains("ui-input--no-focus-edge")
                && !ctrl.classList.contains("ui-disabled");
            const box = isHalo
                ? (ctrl.querySelector(".ui-input__row, .ui-text-input__row, .ui-file-input__row, .ui-field-box, .ui-image-input__surface, .ui-select__trigger, .ui-temporal-input__row, .ui-number-input__row, .ui-color-input__row") || ctrl).getBoundingClientRect()
                : rect;
            const halo = isHalo ? 2.0 : 0.0;

            let stopX = false;
            let stopY = false;
            let passedCameraScene = ctrl.matches(CameraSceneSelector);

            for (let anc = ctrl.parentElement; anc && anc !== document.body && anc !== document.documentElement; anc = anc.parentElement) {
                if (anc.matches(CameraSceneSelector))
                    passedCameraScene = true;
                if (passedCameraScene && anc.matches(CameraViewportSelector)) {
                    stopX = true;
                    stopY = true;
                    break;
                }

                const s = getComputedStyle(anc);
                if (!stopX && isScrollerX(anc, s))
                    stopX = true;
                if (!stopY && isScrollerY(anc, s))
                    stopY = true;
                if (stopX && stopY)
                    break;

                const ox = s.overflowX;
                const oy = s.overflowY;
                if (ox !== "clip" && ox !== "hidden" && oy !== "clip" && oy !== "hidden")
                    continue;

                const ar = anc.getBoundingClientRect();
                if (ar.width === 0 || ar.height === 0)
                    continue;

                if (!stopX && (ox === "clip" || ox === "hidden")) {
                    const mx = ox === "clip" ? (parseFloat(s.overflowClipMargin) || 0) : 0;
                    const clipLeft = ar.left - mx;
                    const clipRight = ar.right + mx;

                    if (rect.left < clipLeft - 0.5 || rect.right > clipRight + 0.5) {
                        issues.push(`[ancestor-clip-x] ${describeEl(ctrl)} rect=[${rect.left.toFixed(1)}..${rect.right.toFixed(1)}] clipped horizontally by ${describeEl(anc)} clip=[${clipLeft.toFixed(1)}..${clipRight.toFixed(1)}] (overflowX=${ox}, overflowClipMargin=${s.overflowClipMargin})`);
                        stopX = true;
                    }
                    else if (halo > 0 && (box.left - halo < clipLeft - 0.5 || box.right + halo > clipRight + 0.5)) {
                        issues.push(`[halo-clip-x] ${describeEl(ctrl)} 2px focus halo [${(box.left - halo).toFixed(1)}..${(box.right + halo).toFixed(1)}] clipped horizontally by ${describeEl(anc)} clip=[${clipLeft.toFixed(1)}..${clipRight.toFixed(1)}]`);
                        stopX = true;
                    }
                }

                if (!stopY && (oy === "clip" || oy === "hidden")) {
                    const my = oy === "clip" ? (parseFloat(s.overflowClipMargin) || 0) : 0;
                    const clipTop = ar.top - my;
                    const clipBottom = ar.bottom + my;

                    if (rect.top < clipTop - 0.5 || rect.bottom > clipBottom + 0.5) {
                        issues.push(`[ancestor-clip-y] ${describeEl(ctrl)} rect=[${rect.top.toFixed(1)}..${rect.bottom.toFixed(1)}] clipped vertically by ${describeEl(anc)} clip=[${clipTop.toFixed(1)}..${clipBottom.toFixed(1)}] (overflowY=${oy}, overflowClipMargin=${s.overflowClipMargin})`);
                        stopY = true;
                    }
                    else if (halo > 0 && (box.top - halo < clipTop - 0.5 || box.bottom + halo > clipBottom + 0.5)) {
                        issues.push(`[halo-clip-y] ${describeEl(ctrl)} 2px focus halo [${(box.top - halo).toFixed(1)}..${(box.bottom + halo).toFixed(1)}] clipped vertically by ${describeEl(anc)} clip=[${clipTop.toFixed(1)}..${clipBottom.toFixed(1)}]`);
                        stopY = true;
                    }
                }

                if (stopX && stopY)
                    break;
            }

            if (!stopX && !ctrl.closest(".ui-table__scroll, .ui-scroll-container, [data-ui-overlay-scrollbars], .ui-scroll") && (rect.left < -0.5 || rect.right > docWidth + 0.5))
                issues.push(`[viewport-bleed-x] ${describeEl(ctrl)} rect=[${rect.left.toFixed(1)}..${rect.right.toFixed(1)}] protrudes outside viewport width 0..${docWidth}`);
        }

        // 2. Hidden input captions when caption attributes are declared on root.
        const captionedRoots = [...document.querySelectorAll("[data-ui-id]:is([data-ui-text-title], [data-ui-text-icon], [data-ui-text-badge-icon], [data-ui-text-badge-title]):not([data-ui-field-expanded])")]
            .filter(el => isVisible(el) && !el.matches(".ui-image-input--shelf:not([data-ui-image-tiles])") && !el.querySelector("[data-ui-sheet]:popover-open"));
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

        // 3. Internal content truncation & unintended scrollWidth > clientWidth on labels/buttons/badges/tabs (transform-scale aware).
        const textRange = document.createRange();
        const isTransparentHitPseudo = (ps) =>
            ps.content === '""'
            && ps.position === "absolute"
            && (ps.backgroundColor === "rgba(0, 0, 0, 0)" || ps.backgroundColor === "transparent")
            && ps.backgroundImage === "none"
            && (ps.borderTopWidth === "0px" || ps.borderTopStyle === "none")
            && ps.boxShadow === "none";

        const hasRealVisualOverflowX = (el, s) => {
            if (el.scrollWidth <= el.clientWidth + 1.5)
                return false;
            if (s.overflowX !== "visible")
                return true;

            const before = getComputedStyle(el, "::before");
            const after = getComputedStyle(el, "::after");
            const hitRight = Math.max(
                isTransparentHitPseudo(after) ? -(parseFloat(after.right) || 0) : 0,
                isTransparentHitPseudo(before) ? -(parseFloat(before.right) || 0) : 0
            );
            if (hitRight <= 0)
                return true;
            if (el.scrollWidth - Math.ceil(hitRight) > el.clientWidth + 1.5)
                return true;
            if (!isTransparentHitPseudo(before) && before.content !== "none" && (parseFloat(before.width) || 0) > el.clientWidth + 1.5)
                return true;
            if (!isTransparentHitPseudo(after) && after.content !== "none" && (parseFloat(after.width) || 0) > el.clientWidth + 1.5)
                return true;

            const elRect = el.getBoundingClientRect();
            const scaleX = el.offsetWidth > 0 ? elRect.width / el.offsetWidth : 1;
            const paddingRight = elRect.left + (el.clientLeft + el.clientWidth) * scaleX;
            const slop = 1.5 * Math.max(1, scaleX);
            if ([...el.children].some(c => isVisible(c) && c.getBoundingClientRect().right > paddingRight + slop))
                return true;

            for (const node of el.childNodes) {
                if (node.nodeType !== Node.TEXT_NODE || !node.textContent || node.textContent.trim().length === 0)
                    continue;
                textRange.selectNode(node);
                if (textRange.getBoundingClientRect().right > paddingRight + slop)
                    return true;
            }

            return false;
        };

        const textHolders = [...document.querySelectorAll(".ui-button, button, .ui-badge, .ui-badge__title, .ui-tab-caption, [role='tab'], .ui-menu-item, .ui-text__title, .ui-input__header")].filter(isVisible);
        for (const el of textHolders) {
            const s = getComputedStyle(el);
            if (hasRealVisualOverflowX(el, s)) {
                const isButtonOrTabOrBadge = el.matches(".ui-button, button, .ui-badge, .ui-badge__title, .ui-tab-caption, [role='tab']");
                if (isButtonOrTabOrBadge || s.textOverflow !== "ellipsis")
                    issues.push(`[content-truncated-x] ${describeEl(el)} scrollWidth=${el.scrollWidth} > clientWidth=${el.clientWidth} (textOverflow=${s.textOverflow})`);
            }
            if ((s.overflowY === "hidden" || s.overflowY === "clip") && el.scrollHeight > el.clientHeight + 2 && s.webkitLineClamp === "none")
                issues.push(`[content-truncated-y] ${describeEl(el)} scrollHeight=${el.scrollHeight} > clientHeight=${el.clientHeight} (overflowY=${s.overflowY})`);
        }

        // 4. Intra-control vertical & horizontal alignment (<= 1.0px tolerance).
        const singleLineButtons = [...document.querySelectorAll(".ui-button, .ui-menu-item, .ui-tab-caption")]
            .filter(el => isVisible(el) && !el.hasAttribute("data-ui-text-description") && !el.closest(".ui-menu--rail"));
        for (const btn of singleLineButtons) {
            const hasDesc = btn.querySelector(".ui-text__description");
            if (hasDesc && isVisible(hasDesc))
                continue;

            const mainBox = btn.querySelector(":scope > .ui-split-button__main") || btn;
            const rect = mainBox.getBoundingClientRect();
            const centerY = rect.top + rect.height / 2;
            const centerX = rect.left + rect.width / 2;
            const content = mainBox.querySelector(":scope > .ui-button__content") || mainBox;
            if (!isVisible(content))
                continue;

            const parts = [...content.querySelectorAll(":scope > .ui-text__icon, :scope > .ui-text > .ui-text__icon, :scope > .ui-text__body > .ui-text__header > .ui-text__title, :scope > .ui-text > .ui-text__body > .ui-text__header > .ui-text__title, :scope > .ui-badge, :scope > .ui-text__body > .ui-text__header > .ui-badge")]
                .filter(p => {
                    if (!isVisible(p))
                        return false;
                    const pos = getComputedStyle(p).position;
                    return pos !== "absolute" && pos !== "fixed";
                });

            for (const part of parts) {
                const pRect = part.getBoundingClientRect();
                const pCenterY = pRect.top + pRect.height / 2;
                if (Math.abs(pCenterY - centerY) > 1.0)
                    issues.push(`[align-center-y] ${describeEl(btn)} part ${describeEl(part)} centerY=${pCenterY.toFixed(2)} vs box centerY=${centerY.toFixed(2)} (diff=${Math.abs(pCenterY - centerY).toFixed(2)}px > 1.0px)`);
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
                        issues.push(`[align-center-x] Icon-only ${describeEl(btn)} iconCenterX=${iCenterX.toFixed(2)} vs box centerX=${centerX.toFixed(2)}`);
                }
            }
        }

        // 5. Inter-control row alignment: uncaptioned button next to captioned input field in the same row.
        const rows = [...document.querySelectorAll(".ui-container, .ui-stack-panel--horizontal")].filter(isVisible);
        for (const row of rows) {
            const children = [...row.children].filter(isVisible);
            if (children.length < 2)
                continue;

            const captionedFields = children.filter(c => {
                const header = c.querySelector(":scope > .ui-input__header, :scope > .ui-input__header-row, :scope > .ui-select__header, :scope > .ui-temporal-input__header");
                const fieldBox = c.querySelector(":scope > .ui-input__row, :scope > .ui-select__trigger, :scope > .ui-temporal-input__row, :scope > .ui-number-input__row");
                return header && fieldBox && isVisible(header) && isVisible(fieldBox);
            });
            const buttons = children.filter(c => c.classList.contains("ui-button") || c.tagName === "BUTTON");

            for (const field of captionedFields) {
                const fRect = field.getBoundingClientRect();
                const fieldBox = field.querySelector(":scope > .ui-input__row, :scope > .ui-select__trigger, :scope > .ui-temporal-input__row, :scope > .ui-number-input__row");
                const boxRect = fieldBox.getBoundingClientRect();
                const boxCenterY = boxRect.top + boxRect.height / 2;

                for (const btn of buttons) {
                    const bRect = btn.getBoundingClientRect();
                    if (bRect.bottom < fRect.top || bRect.top > fRect.bottom)
                        continue;
                    if (Math.abs(bRect.left - fRect.right) > 48 && Math.abs(fRect.left - bRect.right) > 48)
                        continue;

                    const btnCenterY = bRect.top + bRect.height / 2;
                    if (Math.abs(btnCenterY - boxCenterY) > 1.5 && Math.abs(bRect.bottom - boxRect.bottom) > 1.5)
                        issues.push(`[row-field-button-align] ${describeEl(btn)} centerY=${btnCenterY.toFixed(1)} is not level with adjacent captioned field box ${describeEl(field)} boxCenterY=${boxCenterY.toFixed(1)} (missing AlignWithFieldBoxes / UILayout.Ends)`);
                }
            }
        }

        // 6. Interactive cursor check on enabled pressables.
        const openDialog = document.querySelector("dialog[open], [data-ui-dialog][data-ui-dialog-modal]:not([hidden])");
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
            ".ui-select:not(.ui-disabled):not(.ui-readonly):not([data-ui-select-locked]):not(.ui-multi-select[data-ui-select-free-text]) > .ui-select__trigger",
            ".ui-checkbox:not(.ui-disabled):not(.ui-readonly)",
            ".ui-switch:not(.ui-disabled):not(.ui-readonly)",
            ".ui-graph__plan-table tbody tr[tabindex='0']",
            ".ui-graph:not(.ui-graph--connecting) .ui-graph__edge-label",
            ".ui-graph:not(.ui-graph--connecting) .ui-graph__minimap"
        ].join(", ");

        for (const el of [...document.querySelectorAll(pressableSelector)].filter(isVisible)) {
            if (openDialog && !openDialog.contains(el))
                continue;
            if (isDisabledOrReadOnlyControl(el))
                continue;
            const cursor = getComputedStyle(el).cursor;
            if (cursor !== "pointer")
                issues.push(`[interactive-cursor] ${describeEl(el)} has cursor='${cursor}' instead of 'pointer'`);
        }

        // 7. Hit-test occlusion check & optional hover probe tagging (respecting scroller and 2D camera viewports).
        const interactiveSelector = [
            ".ui-button:not(.ui-split-button:not([data-ui-split-mode='menu'])):not(.ui-disabled):not(.ui-loading)",
            ".ui-split-button:not([data-ui-split-mode='menu']):not(.ui-disabled):not(.ui-loading) > .ui-split-button__main",
            ".ui-split-button:not([data-ui-split-mode='menu']):not(.ui-disabled):not(.ui-loading) > .ui-split-button__toggle",
            "button:not(:disabled):not(.ui-disabled):not(.ui-loading)",
            "a[href]:not(.ui-disabled)",
            ".ui-menu-item:not(.ui-disabled)",
            ".ui-tab-caption:not(.ui-disabled)",
            ".ui-breadcrumb:not(.ui-disabled):not([aria-current='page'])",
            ".ui-expander:not(.ui-disabled) > .ui-expander__header",
            ".ui-surface--clickable:not(.ui-disabled)",
            ".ui-select:not(.ui-disabled):not(.ui-readonly):not([data-ui-select-locked]) > .ui-select__trigger",
            ".ui-input--ghost:not(.ui-disabled):not(.ui-readonly) .ui-input__row",
            ".ui-input--ghost:not(.ui-disabled):not(.ui-readonly) .ui-text-input__row",
            ".ui-graph__plan-table tbody tr[tabindex='0']",
            ".ui-graph:not(.ui-graph--connecting) .ui-graph__edge-label",
            ".ui-graph:not(.ui-graph--connecting) .ui-graph__minimap"
        ].join(", ");

        const snapshotChildParts = (el) =>
            [...el.querySelectorAll(":scope > .ui-select__chevron, :scope > .ui-graph__bubble-face, .ui-image-input__placeholder, .ui-image-input__edit, .ui-image-input__pick")]
                .filter(part => getComputedStyle(part).display !== "none")
                .map(part => {
                    const ps = getComputedStyle(part);
                    return `${part.className}:${ps.color}|${ps.backgroundColor}|${ps.backgroundImage}|${ps.opacity}`;
                })
                .join(";");

        const snapshotStyle = (el) => {
            const s = getComputedStyle(el);
            const before = getComputedStyle(el, "::before");
            const after = getComputedStyle(el, "::after");
            const textEl = el.querySelector(".ui-text__title, .ui-text");
            const iconEl = el.querySelector(".ui-text__icon");
            const textColor = textEl ? getComputedStyle(textEl).color : "";
            const iconColor = iconEl ? getComputedStyle(iconEl).color : "";
            const partsSig = snapshotChildParts(el);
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
                beforeSig: before.backgroundColor + "|" + before.backgroundImage + "|" + before.borderColor + "|" + before.opacity + "|" + before.transform,
                afterSig: after.backgroundColor + "|" + after.backgroundImage + "|" + after.borderColor + "|" + after.opacity + "|" + after.transform,
                textColor,
                iconColor,
                partsSig,
                hasSyncIconTitle: Boolean(textEl && iconEl && isVisible(textEl) && isVisible(iconEl) && textColor === iconColor),
                width: r.width,
                height: r.height
            };
        };

        const targets = [];
        const candidates = [...document.querySelectorAll(interactiveSelector)].filter(isVisible);
        let probeIndex = 0;

        for (const el of candidates) {
            if (openDialog && !openDialog.contains(el))
                continue;
            if (isDisabledOrReadOnlyControl(el))
                continue;
            if (el.tagName === "BUTTON" && !el.classList.contains("ui-button") && el.parentElement?.closest(".ui-button:not(.ui-split-button:not([data-ui-split-mode='menu']))"))
                continue;

            const r = el.getBoundingClientRect();
            const cx = r.left + r.width / 2;
            const cy = r.top + r.height / 2;
            if (cx < 2 || cy < 2 || cx > docWidth - 2 || cy > docHeight - 2)
                continue;

            const cameraScene = el.closest(CameraSceneSelector);
            const cameraViewport = cameraScene ? cameraScene.closest(CameraViewportSelector) : null;
            if (cameraViewport) {
                const cr = cameraViewport.getBoundingClientRect();
                if (cx < cr.left + 1 || cx > cr.right - 1 || cy < cr.top + 1 || cy > cr.bottom - 1)
                    continue;
            }

            let clippedByScroller = false;
            for (let anc = el.parentElement; anc && anc !== document.body && anc !== document.documentElement; anc = anc.parentElement) {
                if (cameraViewport && anc === cameraViewport)
                    break;
                const s = getComputedStyle(anc);
                const sx = isScrollerX(anc, s);
                const sy = isScrollerY(anc, s);
                if (!sx && !sy)
                    continue;
                const ar = anc.getBoundingClientRect();
                if ((sx && (cx < ar.left + 1 || cx > ar.right - 1)) || (sy && (cy < ar.top + 1 || cy > ar.bottom - 1))) {
                    clippedByScroller = true;
                    break;
                }
            }
            if (clippedByScroller)
                continue;

            const hit = document.elementFromPoint(cx, cy);
            if (!hit)
                continue;
            if (!el.contains(hit) && !hit.contains(el)) {
                const hitCameraChrome = Boolean(cameraViewport && cameraViewport.contains(hit) && !hit.closest(CameraSceneSelector));
                const sameTableScroll = el.closest(".ui-table__scroll");
                const tableHost = sameTableScroll && el.closest("[data-ui-items-host]");
                const vScroller = tableHost && isScrollerY(tableHost, getComputedStyle(tableHost)) ? tableHost : sameTableScroll;
                const hitHeader = Boolean(tableHost && vScroller && vScroller.scrollTop > 0 && hit.closest(".ui-table__header") && sameTableScroll.contains(hit));
                const hitFooter = Boolean(tableHost && vScroller && vScroller.scrollTop + vScroller.clientHeight < vScroller.scrollHeight - 1 && hit.closest(".ui-data-grid__footer") && sameTableScroll.contains(hit));
                const hitPinned = Boolean(tableHost && sameTableScroll.scrollLeft > 0 && !el.closest(".ui-table__cell--pinned") && hit.closest(".ui-table__cell--pinned") && sameTableScroll.contains(hit));
                const hitStickyTableChrome = hitHeader || hitFooter || hitPinned;

                if (!hitCameraChrome && !hitStickyTableChrome && !hit.closest("[popover], .ui-dialog, .ui-select__popup, .ui-flyout__content, .ui-context-menu, .ui-toast, .ui-tooltip, [data-ui-sticky], [data-ui-region='header']"))
                    issues.push(`[hit-test-occluded] ${describeEl(el)} at (${cx.toFixed(0)}, ${cy.toFixed(0)}) is covered by ${describeEl(hit)}`);
                continue;
            }

            if (!includeHoverTargets || targets.length >= maxHoverTargets)
                continue;
            if (el === document.activeElement || el.contains(document.activeElement))
                continue;
            if (el.matches("[aria-expanded='true']") || el.closest(".ui-select--open, .ui-color-input--open, .ui-temporal-input--open, .ui-language-switcher--open, .ui-theme-switcher--open"))
                continue;
            if (el.matches("[data-ui-selected], [aria-selected='true'], [aria-current='page'], .ui-tab-caption--selected, .ui-menu-item--selected, .ui-menu-item--current, .ui-button[data-ui-value-kind='pressed'][aria-pressed='true']:not([data-ui-drawer-pin])")
                || el.closest(".ui-button-group__item[data-ui-selected]"))
                continue;

            const probeId = `vqa-${probeIndex++}`;
            el.setAttribute("data-vqa-probe", probeId);
            targets.push({
                probeId,
                desc: describeEl(el),
                cx,
                cy,
                rest: snapshotStyle(el)
            });
        }
        """;

    /// <summary>Pure in-page static DOM geometry, clipping, alignment, cursor, and hit-test IIFE (<c>scripts/dom-audit.js</c>).</summary>
    public static string DomAuditScript { get; } = string.Concat(
        "(() => {\n    const includeHoverTargets = false;\n    const maxHoverTargets = 0;\n",
        Indent(AuditCoreDeclarations, 4),
        "\n\n    return {\n        viewport: { width: docWidth, height: docHeight },\n        checkedControls: controls.length,\n        issueCount: issues.length,\n        issues\n    };\n})();\n"
    );

    /// <summary>Function <c>(options) =&gt; { ... }</c> running the static audit and tagging up to <c>options.maxHoverTargets</c> live hover probes.</summary>
    public static string CollectAndTagFunction { get; } = string.Concat(
        "((options) => {\n    const includeHoverTargets = options?.includeHoverTargets !== false;\n    const maxHoverTargets = typeof options?.maxHoverTargets === \"number\" ? options.maxHoverTargets : 40;\n",
        Indent(AuditCoreDeclarations, 4),
        "\n\n    window.__vqaTargets = Object.fromEntries(targets.map(t => [t.probeId, t]));\n    return {\n        viewport: { width: docWidth, height: docHeight },\n        checkedControls: controls.length,\n        issues,\n        targets: targets.map(t => ({ probeId: t.probeId, desc: t.desc, cx: t.cx, cy: t.cy }))\n    };\n})"
    );

    /// <summary>Function <c>(probeId) =&gt; string[]</c> checking computed style delta, cursor, icon/title sync, and layout shift on a hovered probe.</summary>
    public const string CheckHoveredProbeFunction = """
        ((probeId) => {
            const t = window.__vqaTargets?.[probeId];
            const el = document.querySelector(`[data-vqa-probe=${JSON.stringify(probeId)}]`);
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
            const partsSig = [...el.querySelectorAll(":scope > .ui-select__chevron, :scope > .ui-graph__bubble-face, .ui-image-input__placeholder, .ui-image-input__edit, .ui-image-input__pick")]
                .filter(part => getComputedStyle(part).display !== "none")
                .map(part => {
                    const ps = getComputedStyle(part);
                    return `${part.className}:${ps.color}|${ps.backgroundColor}|${ps.backgroundImage}|${ps.opacity}`;
                })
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
                beforeSig: before.backgroundColor + "|" + before.backgroundImage + "|" + before.borderColor + "|" + before.opacity + "|" + before.transform,
                afterSig: after.backgroundColor + "|" + after.backgroundImage + "|" + after.borderColor + "|" + after.opacity + "|" + after.transform,
                textColor,
                iconColor,
                partsSig,
                width: r.width,
                height: r.height
            };

            const problems = [];
            const expectedCursor = el.classList.contains("ui-select__trigger") && el.parentElement?.matches(".ui-multi-select[data-ui-select-free-text]")
                ? "text"
                : "pointer";
            if (hov.cursor !== expectedCursor && !el.classList.contains("ui-input__row") && !el.classList.contains("ui-text-input__row"))
                problems.push(`[hover-cursor] ${t.desc} cursor on hover is '${hov.cursor}' (expected '${expectedCursor}')`);

            const visualChanged =
                hov.bg !== t.rest.bg
                || hov.bgImg !== t.rest.bgImg
                || hov.color !== t.rest.color
                || hov.filter !== t.rest.filter
                || hov.shadow !== t.rest.shadow
                || hov.border !== t.rest.border
                || hov.decor !== t.rest.decor
                || hov.opacity !== t.rest.opacity
                || hov.beforeSig !== t.rest.beforeSig
                || hov.afterSig !== t.rest.afterSig
                || hov.textColor !== t.rest.textColor
                || hov.iconColor !== t.rest.iconColor
                || hov.partsSig !== t.rest.partsSig;

            if (!visualChanged)
                problems.push(`[missing-hover-visual] ${t.desc} showed zero computed visual change on pointer :hover`);

            if (t.rest.hasSyncIconTitle && hov.textColor !== hov.iconColor)
                problems.push(`[hover-icon-title-desync] ${t.desc} iconColor='${hov.iconColor}' != titleColor='${hov.textColor}' on :hover`);

            if (Math.abs(hov.width - t.rest.width) > 0.5 || Math.abs(hov.height - t.rest.height) > 0.5)
                problems.push(`[hover-layout-shift] ${t.desc} size jumped on :hover from ${t.rest.width.toFixed(1)}x${t.rest.height.toFixed(1)} to ${hov.width.toFixed(1)}x${hov.height.toFixed(1)}`);

            return problems;
        })
        """;

    /// <summary>Finishes running animations and yields one frame so animation-completion microtasks (such as <c>data-ui-folding</c> cleanup) settle.</summary>
    public const string SettleAnimationsScript = """
        () => {
            document.documentElement.getAnimations({ subtree: true }).forEach(a => {
                try { a.finish(); } catch {}
            });
            return new Promise(resolve => requestAnimationFrame(() => resolve(true)));
        }
        """;

    /// <summary>IIFE clearing temporary <c>data-vqa-probe</c> attributes and <c>window.__vqaTargets</c>.</summary>
    public const string CleanupProbesScript = """
        (() => {
            for (const el of document.querySelectorAll("[data-vqa-probe]"))
                el.removeAttribute("data-vqa-probe");
            delete window.__vqaTargets;
            return true;
        })()
        """;

    /// <summary>Builds the standalone Playwright MCP runner (<c>scripts/playwright-audit.js</c>) from the canonical functions.</summary>
    public static string PlaywrightAuditScript { get; } = string.Concat(
        "async (page) => {\n",
        "    await page.evaluate(\n",
        Indent(NormalizeNewlines(SettleAnimationsScript), 8),
        "\n    );\n",
        "    await page.screenshot();\n",
        "    await page.mouse.move(0, 0);\n\n",
        "    const staticReport = await page.evaluate(\n",
        Indent(CollectAndTagFunction, 8),
        ",\n        { includeHoverTargets: true, maxHoverTargets: 40 }\n    );\n\n",
        "    const allIssues = [...staticReport.issues];\n\n",
        "    for (const target of staticReport.targets) {\n",
        "        await page.mouse.move(target.cx, target.cy);\n",
        "        const hoverCheck = await page.evaluate(\n",
        Indent(NormalizeNewlines(CheckHoveredProbeFunction), 12),
        ",\n            target.probeId\n        );\n",
        "        if (hoverCheck && hoverCheck.length > 0)\n",
        "            allIssues.push(...hoverCheck);\n",
        "    }\n\n",
        "    await page.evaluate(() => {\n",
        "        for (const el of document.querySelectorAll(\"[data-vqa-probe]\"))\n",
        "            el.removeAttribute(\"data-vqa-probe\");\n",
        "        delete window.__vqaTargets;\n",
        "    });\n",
        "    await page.mouse.move(0, 0);\n\n",
        "    return {\n",
        "        viewport: staticReport.viewport,\n",
        "        checkedControls: staticReport.checkedControls,\n",
        "        probedHoverTargets: staticReport.targets.length,\n",
        "        issueCount: allIssues.length,\n",
        "        issues: allIssues\n",
        "    };\n",
        "}\n"
    );

    /// <summary>Builds a self-invoking expression for WebView2 <c>ExecuteScriptAsync</c>, which does not pass arguments separately.</summary>
    public static string BuildCollectAndTagInvocation(bool includeHoverTargets = true, int maxHoverTargets = 40)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{CollectAndTagFunction}({{\"includeHoverTargets\":{(includeHoverTargets ? "true" : "false")},\"maxHoverTargets\":{maxHoverTargets}}})"
        );

    /// <summary>Builds a self-invoking expression for WebView2 <c>ExecuteScriptAsync</c> checking one hovered probe.</summary>
    public static string BuildCheckHoveredProbeInvocation(string probeId)
        => $"{NormalizeNewlines(CheckHoveredProbeFunction)}({JsonSerializer.Serialize(probeId)})";

    private static string Indent(string text, int spaces)
    {
        var pad = new string(' ', spaces);
        var normalized = NormalizeNewlines(text);
        var lines = normalized.Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length > 0)
                lines[i] = pad + lines[i];
        }

        return string.Join('\n', lines);
    }

    private static string NormalizeNewlines(string text)
        => text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
