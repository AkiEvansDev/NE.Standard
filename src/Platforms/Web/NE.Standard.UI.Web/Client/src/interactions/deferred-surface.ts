import { isDeferredSurfaceTemplate } from "../addressing/deferred-surface.ts";
import { flushRootMutations } from "./dom-mutations.ts";

/**
 * Replaces an inert deferred surface `<template>` inside `surface` with its live DOM fragment, flushes root mutations so all
 * component engines adopt newly connected descendants synchronously, and runs `onMount` hydration.
 */
export function mountDeferredSurface(surface: HTMLElement, root: ParentNode, onMount?: () => void): boolean {
    for (const child of surface.children) {
        if (child.localName === "template" && isDeferredSurfaceTemplate(child)) {
            const template = child as HTMLTemplateElement;

            if (template.content !== undefined) {
                template.replaceWith(template.content);
                flushRootMutations(root);
                onMount?.();
                return true;
            }

            return false;
        }
    }

    return false;
}
