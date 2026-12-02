# Before the next release: plan

Status (2026-12-02): the owner answered the questions (section 5); ready to start with PR 1. Three pull requests, in this order: the docs reorganisation, "Duplicate" opens the copy and starts a rename, "Close all tabs".

## 1. Where the project stands

Checked on 2026-12-02. `main` is at `a8152d5` (merge of PR 45), CI is green on it, there are no open pull requests, and every remote branch is merged. All three pull requests of `tree-features-plan.md` are done, as are the import options (PR 40), `new-features-plan.md`, `import-export-plan.md` and `tree-and-tabs-fixes-plan.md`. The last published release is 0.4.0; `Directory.Build.props` still says 0.4.0.

Loose ends found, to be fixed in PR 1:

- `STATUS.md` still calls `feature/import-options` and `feat/single-collection-tree` unreleased branches. Both are merged (PRs 40 and 45).
- `RELEASE_NOTES.md` ("Unreleased") has no line for the two import options, although `STATUS.md` says it needs one: "Add authentication from the specification" and the folder target in an existing collection.
- The local checkout was on the merged branch `feat/single-collection-tree`. It is now on `docs/pre-release-plan`, made from an up-to-date `main`. The old local branch is kept.
- The status line of `tree-and-tabs-fixes-plan.md` says part of the work is "on branch `feat/reorder-tabs-and-folders`". That branch shipped in 0.4.0.

Not blockers, and stay in "Open": Linux was tried only under WSL2 (no full desktop); a drag with "Track active request" on was not tried on Linux; the 0.4.0 list "Not checked" (import from URL against live swagger-ui-express, springdoc, FastAPI and Redoc services).

## 2. PR 1: reorganise `docs/`

Branch `docs/reorganise`. Docs only, no code. The target is the layout of `C:\Vibe\StreamDraft\docs`: a short status, a short plan, the architecture, and everything finished in `history/`. The architecture stays full, as asked.

Target:

```
docs/
  status.md                 current state and next step, 5 KB at most (now 14 KB)
  plan.md                   closed work in one line each, the current work in detail, 8 KB at most
  architecture.md           ARCHITECTURE_PLAN.md, kept whole
  design.md                 sections 1 to 7, 9, 10 of implementation-plan.md (how the code is built)
  portability-checklist.md  unchanged: the release skill and verify-release-wsl.sh use it
  history/
    implementation-progress-M0-M11.txt   already there
    implementation-plan-milestones.md    section 8, 11 and 12 of implementation-plan.md
    new-features-requirements.md         moved
    new-features-plan.md                 moved
    import-export-plan.md                moved
    tree-and-tabs-fixes-plan.md          moved
    tree-features-plan.md                moved
    pre-release-plan.md                  this file, once the three PRs are merged
    status-0.4.0-and-after.md            the old STATUS.md, frozen, before it is cut down
```

Steps, one commit each:

1. `git mv` the five finished plans into `history/`. Change only their status line to "done" with the PR numbers (the one stale line above is included). Do not edit anything else in them.
2. Split `implementation-plan.md`: sections 1 to 7, 9 and 10 become `design.md` (the file `CLAUDE.md` calls "how the code is built"); sections 8, 11 and 12 (milestones, risks, open items before M0, all history) go to `history/implementation-plan-milestones.md`. Renumber nothing inside the moved text, so old references stay searchable.
3. Rename `ARCHITECTURE_PLAN.md` to `architecture.md` and `STATUS.md` to `status.md`, as in StreamDraft (lowercase, and the old no-uppercase rule for new files). On Windows a case-only rename needs two `git mv` steps. In `architecture.md` change only the status line: sections 7 and 8 are marked as history already and stay.
4. Copy the old `STATUS.md` to `history/status-0.4.0-and-after.md`, then rewrite `status.md` in StreamDraft's shape: Now, Next, Open, and a few lines of setup. The per-feature "Checked ... by the off-screen driver" paragraphs, the Releases table and the hashes go to the archive copy (the hashes are on the Releases page and in `SHA256SUMS.txt`). Keep: the current state, the unreleased list in one line per feature, the Open list, "How things are set up" in short, and "Decisions worth remembering". Fix the two stale branch statements.
5. Write `plan.md`: milestones M0 to M11 and the 0.3.0 and 0.4.0 feature batches and the tree work as one line each with the PR numbers and a link to `history/`; "Next" holds the three tasks of this plan as one line each.
6. Update every reference. Found by search: `CLAUDE.md` (Where to look, Commands), `README.md` (two links to `STATUS.md`, `ARCHITECTURE_PLAN.md` and `implementation-plan.md`), `.claude/commands/release.md` (`STATUS.md`), `scripts/verify-release-wsl.sh` and the portability checklist (`ARCHITECTURE_PLAN.md`). After the edits, `rg` for each old file name must find nothing outside `docs/history/`. Add to `CLAUDE.md` the StreamDraft rules: `docs/status.md` stays under 5 KB and holds no history, `docs/plan.md` stays under 8 KB.
7. Separate commit, `docs(release-notes)`: add the missing "Unreleased" line for the two import options (check the wording against the import dialog).

Checks: `rg` finds no dead link (every `](...md)` target exists); the size limits hold; `.\scripts\build.ps1 -SkipSmokeTest` still passes, because `build.ps1` and the license step read some files under `scripts/`, not `docs/` (confirm with a search before relying on it).

## 3. PR 2: "Duplicate" opens the copy and starts a rename

Branch `feat/duplicate-rename`. Today `CollectionsTreeViewModel.DuplicateAsync` (`CollectionsTreeViewModel.cs:412`) reloads the tree and stops. "New request" raises `RequestCreated`, and `MainWindowViewModel.OnRequestCreated` opens the tab without moving the focus into it, then calls `Sidebar.BeginRenameOfNew`. The name box already takes the focus and selects all its text when it appears (`Behaviors/InPlaceEdit.cs:71`), so no view code changes.

Decided by the owner (question 1): open the copy in a tab, then behave as if the user had pressed Rename.

Change:

- `CollectionsTreeViewModel`: a new event `RequestDuplicated(Guid)`, raised at the end of `DuplicateAsync` after the reload. A new public `BeginRename(Guid requestId)` does `Reveal(id)?.BeginRename()` (the existing `BeginRenameOfNew` is the same with the new-request flavor).
- `MainWindowViewModel`: `OnRequestDuplicated` opens the tab with `focusEditor: false` and then calls `Sidebar.BeginRename(id)`, in that order, for the reason in the comment on `OnRequestCreated`.
- The rename is the plain one, as from the menu or F2: Enter saves the name, Escape keeps the copy's name, and the focus is not sent to the tree explicitly (as with F2 today: after the box closes nothing has the focus). It does not jump to the URL box, as the new-request rename does. If the owner wants the jump after all, it is one flag (`BeginRenameOfNewRequest`), so say so when trying it by hand.
- A copy that an active filter would hide stays visible, because the reload keeps the selected row (found while testing, as for a new request). A request without any row starts no rename (`Reveal` returns null); the tab still opens.

Tests: a new `DuplicateRenameTests` for the tree (the pattern of `NewRequestRenameTests`, same `TreeFixtures`), and one in `MainWindowViewModelTests`:

- After a successful duplicate the copy is selected and `IsEditing` is true, `IsNamingNewRequest` is false, and `EditName` equals the copy's name; `RequestDuplicated` was raised once with the copy's id.
- Enter commits through `RenameAsync` with the typed name; Escape renames nothing and ends the edit; the URL box is not asked for in either case (parameterized).
- A failed duplicate sets the status message, raises no event and starts no rename.
- A copy hidden by the filter starts no rename. In the one-collection display the copy's collection is shown.
- The main window view model opens a tab for the copy before the rename starts.

Run: the real app with the off-screen driver (memory: reference-offscreen-app-driver): duplicate from the menu, check that the tab opened, the name box has the focus with all text selected, type a name, Enter, and check the tab title follows; then Escape; then a duplicate in a folder under a filter. The owner then tries it by hand. Update `RELEASE_NOTES.md` (Unreleased) and the one line in `status.md`.

## 4. PR 3: "Close all tabs"

Branch `feat/close-all-tabs`.

Behaviour: View > "Close _all tabs", directly under "Previous request tab", shortcut Ctrl+Shift+F4 (the key that closes one tab is Ctrl+F4, so the pair is easy to remember).

- No tab has unsaved changes: all tabs close, no question.
- Some do: one question for all of them, with Save, Don't save and Cancel. Cancel closes nothing. Don't save closes every tab. Save saves every changed tab and then closes every tab that was saved.
- Save: linked tabs are saved first, then each tab that is not in a collection yet needs a place and a name, so its Save request dialog opens (one per such tab, because each needs its own destination). That is not a second "save?" question. If one of those dialogs is cancelled or a save fails, that tab stays open and unsaved (the first such tab is selected), and every other tab closes (owner's answer to question 4). `SaveAllAsync` (`TabStripViewModel.cs:402`) stops at the first never-saved tab that stays unsaved, so the close step must not rely on it saving the rest. Either it continues past a cancelled tab, or `CloseAllAsync` closes the tabs that are clean after it returns; the second needs no change to `SaveAllAsync`, and a tab not yet reached by the stopped save would stay open and unsaved, which is the same outcome for the user. Decide while coding, with a test for it.
- The question lists the names: `3 requests have unsaved changes: "Login", "Search" and "Untitled". Save them before closing all tabs?`; more than five names end with "and N more".
- A request still being sent is cancelled, as when one tab is closed.
- The command is disabled while no tab is open.

Change, by file:

- `Services/ISaveChangesPrompt.cs` and `SaveChangesPrompt.cs`: a second method `AskAsync(IReadOnlyList<string> requestNames, ...)`, the same three results. `ViewModels/SaveChangesViewModel.cs`: a second constructor with the longer message. The window is reused as it is; check that five names fit its fixed height of 180, else let it grow with the text.
- `TabStripViewModel`: `CloseAllCommand` (`AsyncRelayCommand`, enabled when `HasTabs`, `RaiseCanExecuteChanged` in `OnTabsChanged`) and `CloseAllAsync()` with the rules above. Closing uses a new `RemoveTabs(IReadOnlyCollection<RequestTabViewModel>)`: cancel and unhook every tab, remove it from `_recent` and from `Tabs`, and when the selected tab goes, select the first tab that stays (or none), all inside one `ChangeTabs`. Calling `RemoveTab` in a loop would re-select a neighbour after every removal and report the active tab each time (which would also move the tree's tracking).
- `MainWindow.axaml`: `<KeyBinding Gesture="Ctrl+Shift+F4" .../>` and the menu item with `InputGesture="Ctrl+Shift+F4"`, after a separator below "Previous request tab". The mnemonic `a` is free in the View menu.
- The stored tab list becomes empty through the existing autosave; a test confirms the empty list is saved, so a restart does not bring the tabs back.

Tests, in `TabStripCloseAllTests` (with `TabStripFactory`, parameterized where the cases are alike):

- No tabs: the command cannot run. Only clean tabs: all close and the prompt is never called.
- Dirty tabs: the prompt is called once, with the names of the dirty tabs only, whatever their number. Save: every dirty tab is saved, then all close. Don't save: nothing is saved, all close. Cancel: nothing is saved or closed.
- Save with a tab that stays dirty (a cancelled destination dialog): that tab stays open and selected, the saved tabs close.
- After closing all, `SelectedTab` is null, `HasTabs` is false, and the active tab is reported once.
- `SaveChangesViewModel`: the message for one, three and eight names.

Run: off-screen driver with several tabs, clean and with edits, plus a tab never saved; all four answers; the menu item and Ctrl+Shift+F4. Real keys on Linux under Xvfb (memory: reference-wsl-real-input), because some window managers keep Ctrl+Shift+F-keys for themselves. README shortcut table (next to Ctrl+F4, `README.md:120`), `RELEASE_NOTES.md`, `status.md`, and the shortcut line in `design.md`.

## 5. Decisions of the owner (2026-12-02)

1. "Duplicate": open the copy in a tab, then behave as if the user had pressed Rename.
2. File names in lowercase: `status.md` and `architecture.md`.
3. `design.md` for the "how it is built" sections of the implementation plan.
4. Close all: tabs that were saved close; a tab that cannot be saved stays open.
5. `status.md` limit: 5 KB, to stop it growing.

## 6. After the three pull requests

Run `/release` for the next version. The changes since 0.4.0 are features, so 0.5.0 is the natural number. The release notes need the "Unreleased" section turned into a version section; the `release` command and the portability checklist (Windows and Linux) apply as before. Tags are pushed by the owner.
