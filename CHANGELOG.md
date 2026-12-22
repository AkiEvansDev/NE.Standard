# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.22.5

### Fixed

- Ignored top-layer Popover API `toggle` events in built-in `toggle` listeners, value sync, reactive sources, and value interactions, and restricted value-interaction and reactive-source updates to component value targets (including `checked-radio` groups and `<details>`).
- Fixed text-trigger items with empty `insertText` to replace the trigger token cleanly instead of falling back to the prefix and title or inserting token padding.
- Cleared active IME composition commit pauses on non-composing `input`, `change`, `focusout`, and `drop` so programmatic replacements do not leave debounced commits stalled.
