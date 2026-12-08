import { DialogTemplateAttribute, FlyoutTemplateAttribute } from "./dom-attributes.ts";

/** Whether a `<template>` holds a closed dialog or flyout surface deferred until its first open. */
export function isDeferredSurfaceTemplate(element: Element): boolean {
    return element.hasAttribute(DialogTemplateAttribute) || element.hasAttribute(FlyoutTemplateAttribute);
}
