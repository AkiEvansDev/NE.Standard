# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 4.2.1

### Changed

- Exported `mixins/surface-image.less` (`.ui-surface-image`) in the Web client plugin stylesheet (`ne-standard-ui.less`) so add-on surfaces share the same background image, dim veil, and blur layer contract.

### Fixed

- **Template `TargetFallbackValue` resolution on custom row models**: fixed server-side item-scope rendering (`WebComponentRendererBase`), `UIClientPage`, and client `ItemsTemplateRenderer` multi-hop paths so authored fallback values on built-in templates (such as `DefaultRowTemplate` configured via `ConfigureDefaultRow(row => row.SetTooltipImagePlacement(...))`) apply when a custom row model omits the optional bound property, while keeping explicit per-row overrides intact.
