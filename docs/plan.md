# RestDraft: plan

Updated: 2026-12-02. Closed work is one line each, the current work is in detail. Keep this file under 8 KB. The state is in `status.md`; the finished plans are in `history/`.

## Closed

- **M0 to M11 (2026-10, releases 0.1.0 and 0.1.1):** foundations, request builder and sending, collections, history, body editor, environments and secrets, tabs and settings, UX polish, the Windows release, Linux verification and release, signing outcome, rename to RestDraft. The plan is `history/implementation-plan-milestones.md`, the log `history/implementation-progress-M0-M11.txt`.
- **0.2.0 (2026-11-13, PRs 8 to 13):** window state, tree icons, a taller body editor, a splitter fix, the analyzer warnings policy.
- **0.3.0 (2026-11-18, PRs 15 to 19):** the folder package instead of a single exe, the common filter popup, import and export of Insomnia v5 YAML. Plan: `history/import-export-plan.md`.
- **Tree and tab fixes (PRs 22 to 24, in 0.4.0):** keys and looks of the tree, reordering of tabs and folders by dragging. Plan: `history/tree-and-tabs-fixes-plan.md`.
- **0.4.0 (2026-11-28, PRs 25 to 38):** license notices, app icon, new request with a rename, tracking of the active request, search in the response, OpenAPI and Swagger import from a file and from a URL. Plan: `history/new-features-requirements.md`, `history/new-features-plan.md`.
- **Import options (PR 40, unreleased):** authentication from the specification, and a folder target in an existing collection.
- **Tree features (PRs 42 to 45, unreleased):** selecting, dragging and deleting several items, "Move to..." with a folder tree, one collection at a time. Plan: `history/tree-features-plan.md`.
- **Docs reorganisation (PR 1 of `pre-release-plan.md`):** `status.md`, `plan.md`, `architecture.md`, `design.md` and `history/`.

## Current: before 0.5.0

The detail of each task is in `pre-release-plan.md` (to move to `history/` when all three are merged).

1. **Docs reorganisation** (`docs/reorganise`): this change. No code.
2. **"Duplicate" opens the copy and starts a rename** (`feat/duplicate-rename`, PR 2): after a duplicate the copy opens in a tab and its name box is in edit mode, as after Rename. Enter keeps the typed name, Escape keeps the copy's name. Tests for the tree and the main window view model, a run in the real app off-screen, then the owner tries it by hand.
3. **"Close all tabs"** (`feat/close-all-tabs`, PR 3): View > "Close _all tabs", Ctrl+Shift+F4. With unsaved tabs one question lists their names (Save, Don't save, Cancel). A tab that cannot be saved stays open; all others close. One `RemoveTabs` call so the selection and the tracking move once. Tests in `TabStripCloseAllTests`, a run with all four answers, real keys on Linux under Xvfb.

## Next

- Release 0.5.0 with `/release` (notes: turn "Unreleased" into a version section; portability checklist for Windows and Linux; the owner pushes the tag).
- After that: the "Open" list in `status.md`, and anything new from use. New work starts as a short plan in a pull request, not as a new long document.
