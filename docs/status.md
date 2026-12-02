# RestDraft: status

Updated: 2026-12-02. Keep this file under 5 KB and free of history. Finished detail goes to `history/` (the full former status, with the checks, releases table and hashes, is `history/status-0.4.0-and-after.md`). The plan is `plan.md`.

## Now

Version 0.5.0 is the latest published release (2026-12-02, Windows x64 and Linux x64, unsigned). `main` has nothing unreleased. What 0.5.0 added is in its section of `RELEASE_NOTES.md`; where to read the code:

- Import options in the preview, for files and URLs: "Add authentication from the specification" and a folder target in an existing collection (PR 40).
- Several folders or requests of one parent can be selected, dragged and deleted together (PR 42; read the comment on `ViewModels/TreeSelection` before changing it).
- "Move to..." in the tree menu, and a tree of folders in the move and save dialogs (PRs 43, 44; `Views/FolderPickerTree`).
- "Close all tabs": View menu and Ctrl+Shift+F4; one question for the tabs with unsaved changes, and a tab that cannot be saved stays open (PR 3 of `pre-release-plan.md`; `TabStripViewModel.CloseAllAsync`, `RemoveTabs`).
- "Duplicate" opens the copy in a tab and starts a plain rename of it (PR 2 of `pre-release-plan.md`; `RequestDuplicated` in `ViewModels/CollectionsTreeViewModel`).
- A setting, off by default, shows one collection at a time (PR 45; `ViewModels/CollectionPickerViewModel`, `ViewModels/TreeContent`). With tracking on, applying or clearing a filter switches to the collection of the active request when the result shows it there (kept by the owner's decision, 2026-12-01).

All of these were tried by the owner by hand on Windows. On Linux (WSL2, virtual X display) the tree selection and the one-collection display were exercised with real mouse and keys.

## Releases

| Version | Date | SHA-256 of the zip / the tarball |
|---|---|---|
| v0.5.0 | 2026-12-02 | `cd03b9e9fb11b53d9040373f4c339c580b845c874a99e6833d956cb22efebad7` / `c0ee6e6b73b12a7d08f87d0d33237500c37d91c7ef3ef6193eef669ef4bc8c3b` |

Earlier releases and their hashes: `history/status-0.4.0-and-after.md`. 0.5.0 was checked on the published assets: hashes, layout, executable bits, and the data folder and log of the Windows zip and, in WSL2, of the Linux tarball (`scripts/verify-release-wsl.sh`, 0 failures). No result of the manual portability checklist is recorded for 0.5.0.

## Next

Nothing planned. New work starts from the backlog under "Open" or from a new plan in `plan.md`.

## Open

- **Not checked:** Import from URL against running swagger-ui-express, springdoc, FastAPI and Redoc services (samples in tests only); a drag with "Track active request" on, on Linux; a full Linux desktop and other distributions. No test runs the whole import flow, because the dialog services find the main window through a static locator.
- **Known:** on a page with several specifications the remembered base URL is offered for any of them. A crafted file with thousands of chained references is slow to read (10,000 took 77 s).
- **Long unbroken line:** the editor wraps a line without spaces very slowly (200,000 characters took 25 s), so a minified response can freeze the response view. A selection far down a very long line is slow too, and Escape in the response search shows it.
- **Licenses:** Avalonia contains MS-PL code (listed in the notices). The libraries compiled into ANGLE besides xxHash were not verified. Releases up to 0.3.0 have no notice files and contain TextMateSharp, removed because it appears derived from an EPL-2.0 project (`architecture.md`, Q15).
- **Code signing:** SignPath Foundation declined (2026-10, not enough visibility). Reapply when the project has stars, forks, contributors and mentions.
- **Backlog:** the known limitations in `RELEASE_NOTES.md`. No issues are filed yet; GitHub Issues is the place.

## How things are set up

- **CI:** `ci.yml` has a Windows and a Linux job (`ubuntu-24.04`), both run `scripts/build.ps1`. `release.yml` builds both from a `v*` tag and drafts the release. Rulesets `protect-main` and `protect-release-tags` (admin bypass).
- **Build policy:** no `TreatWarningsAsErrors`; nullable warnings and the rules listed in `.editorconfig` fail the build (a new SDK rule broke unchanged code on 2026-11-13).
- **Coverage:** a warning below 80% for Domain and Application, never a gate.
- **License notices:** `build.ps1` fails when a shipped component has no license text, or when a package listed in `scripts/licenses/package-notices.json` changes version.
- **App icon:** after changing `src/RestDraft.UI/Assets/app-icon.svg`, run `dotnet run scripts/icon/MakeIcon.cs`.

## Decisions worth remembering

- Data stays next to the executable; no installer.
- The package is a folder of files, not a single exe (2026-11-18, Q13); Linux packages are `.tar.gz` built on Linux.
- A slow first window under WSL is WSLg warming up, not the app (`CLAUDE.md`, Gotchas).
- Linux limitations and the unsigned warnings are in `RELEASE_NOTES.md` and the README.
