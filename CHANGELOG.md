# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.16.1

### Fixed

- **Page switcher field chevron hover/open states and `Ghost` label ink:** unifies `.ui-switcher-field` (`LanguageSwitcherComponent` and `ThemeSwitcherComponent` in `UISwitcherVariant.Field`) with `SelectComponent` so `.ui-select__chevron` steps up to `var(--ui-color-on-surface)` on pointer `:hover` and while open (alongside the `180deg` chevron rotation), and includes `.ui-language-switcher__label` and `.ui-theme-switcher__label` in `Ghost` fields' focused/open hover ink (`var(--ui-text-selected)`).
