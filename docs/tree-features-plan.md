# Collections tree: multi-select, "Move to..." and single-collection display

Status (2026-12-01): decisions agreed with the owner (section 7). PR 1 and PR 2 are merged, as is the change that made the folder picker of PR 2 and that of the save dialog a tree (D9). PR 3 is implemented on `feat/single-collection-tree` (see `STATUS.md`).

## 1. Delivery

Three pull requests after this document, in this order: each builds on the one before. Each starts from an up-to-date `main`, ends with tests green on both CI jobs and a run of the app, and updates `README.md`, `RELEASE_NOTES.md` and `STATUS.md`.

| PR | Branch | Content | Size |
|---|---|---|---|
| 0 | `docs/tree-features-plan` | This plan | docs |
| 1 | `feat/tree-multi-select` | Select several folders or requests of one parent; drag them to a new parent; delete them together | M to L |
| 2 | `feat/tree-move-to` | "Move to..." in the tree menu, with a folder picker | S to M |
| 3 | `feat/single-collection-tree` | Setting: show one collection at a time, chosen in a combo box | M |

## 2. Today

- `CollectionsTreeViewModel` holds one `SelectedNode`; `Roots` are the collection nodes.
- A drag carries one `TreeNodeViewModel`. `DropZones` says which part of a row is under the pointer, `DropPlanner` turns it into a target folder and a sibling to go in front of, and `CollectionTreeService.MoveAsync` moves one node in one save.
- Deleting asks first, then calls the collection, folder or request service for one node.
- `CollectionsTreeViewModel` (about 440 lines) and `CollectionsTreeView.axaml.cs` (about 330 lines) are already large, so classes are extracted before behaviour is added.

## 3. Checked in Avalonia 12.1.4

A throwaway headless program tried `TreeView` with `SelectionMode="Multiple"` (2026-11-30). These results shape the design.

| Action | Result | Consequence |
|---|---|---|
| Plain left press on a row that is already selected, with several selected | The selection collapses to that row on the press | A drag of several rows must take the press before the tree does |
| The same press marked handled in the tunnel phase | The selection stays; the focus does not end up on the row | Handle it, focus the row ourselves, collapse on release if no drag started |
| Right click on a selected row | The selection stays | The menu must then apply to all selected rows |
| Setting `SelectedItem` from code | The selection collapses to that item | `Reveal`, rename and reload stay single-selection without extra code; opening the menu must not set it for a row that is already selected |
| Shift+click, Ctrl+A | Select a range of rows, or all of them (tried on one level only); the tree has no same-parent rule | The rule needs our own selection logic |
| Shift+Down | Does not extend the selection | No keyboard range selection to restrict |
| An observable list assigned as `SelectedItems` | The tree highlights its items and writes user changes back to it | The view model can own the selection |
| Replacing the items of a `ComboBox` | It writes `null` to the bound selection, then the old item again | The collection picker ignores `null`. PR 3 found that this is not enough: when the chosen item changes too, the box ends up empty, so the picker selects nothing before it replaces the items |

Not tried before PR 1: a real operating system drag started from a handled press, and compiled bindings of `SelectedItem` and `SelectedItems` together. PR 1 showed that both work, on Windows and on Linux: `SelectedItem` is bound two ways and `SelectedItems` one way, since the tree writes into the list. It also found that the selection collapses when the `SelectedItem` binding echoes a value the tree set itself (`TreeSelection` avoids this), and that the tree's own Ctrl+Space and Ctrl+right click add a row whatever its parent, so the app handles both.

## 4. PR 1: multi-select, drag and delete

### 4.1 Selection

- Ctrl+click adds or removes a row. Shift+click selects the siblings between the anchor (the last row clicked without Shift) and the clicked row, replacing the selection. Ctrl+A selects all siblings of the selected row.
- All selected rows share one parent. Folders and requests can be mixed. Collections are never part of a multi-selection. A Ctrl or Shift click on a row with another parent changes nothing and says "Only items in the same folder can be selected together."
- Rows inside an expanded sibling are not part of a Shift range: the range runs over siblings, not over visible rows.
- Ctrl and Shift clicks never open a request and never start a drag.
- A right click (or Shift+F10) on a selected row keeps the selection, and the menu offers only what applies to all of it: Delete, and from PR 2 "Move to...". On a row that is not selected it selects only that row and opens its usual menu.
- With several rows selected, F2 and Enter do nothing, and the toolbar's "New folder" and "New request" are disabled.

### 4.2 Drag and drop

- A press on a selected row, followed by a drag, moves the whole selection. The same press released without a drag selects only that row, and opens a request when single-click opening is on.
- A drop works like today's: into a folder or collection, or before or after a row, also within the same parent. Folders stay above requests; the moved items keep their tree order, whatever order they were clicked in. No drop is offered on a selected row or inside a selected folder.
- The move is all or nothing, in one save. A name already used in the target refuses the whole move and names the clashing items.
- Afterwards the target is expanded and the moved items stay selected.

### 4.3 Delete

- The Delete key or the menu deletes all selected rows after one question, for example "Delete 7 items: 'A', 'B', 'C', 'D', 'E' and 2 more? Their contents and any unsaved edits in open tabs are lost. This cannot be undone."
- Cancel keeps the selection. The delete is all or nothing, in one save. Open tabs of deleted requests close, as today.
- Deleting a folder deletes all it holds, also what a filter hides, as today.
- Deleting one row is unchanged.

### 4.4 Steps

1. Refactor, no behaviour change: move the drag and drop handlers of `CollectionsTreeView` into `Behaviors/TreeDragDrop` (like `TabReorder`), the context menu code into `Behaviors/TreeContextMenu`, and the expanded-id bookkeeping of the view model into `TreeExpansionState`.
2. Spike inside the branch: bind `SelectedItems`, take a handled press and drag several rows in the running app on Windows. If a drag cannot start from a handled press, change the selection on release instead and restore it when a drag starts.
3. `ViewModels/TreeSelection`: the observable list of selected nodes, the anchor, `SelectOnly`, `Toggle`, `SelectRange`, `SelectSiblings`, `Contains`, `IsMultiple`, and `InTreeOrder`. It enforces the same-parent rule and says when it ignored a click. It knows no Avalonia types. `SelectedNode` stays as the primary row.
4. `CollectionsTreeView.axaml`: `SelectionMode="Multiple"` and the `SelectedItems` binding. `Behaviors/TreeSelectionInput` handles, in the tunnel phase, Ctrl and Shift presses, the press on a row of a multi-selection, and Ctrl+A. Expander presses and the rename box stay as they are.
5. `ViewModels/TreeMenu`: which menu items apply to the clicked row and the selection, and the commands they run.
6. `DropPlanner`: `CanDrop` and `Plan` take the list of dragged nodes (a single drag is a list of one). `DropPlan` becomes target folder, folder anchor, request anchor and node to expand. An anchor is never one of the dragged nodes, and a drop that keeps the order gives no plan.
7. Application: a `NodeMove` record (node ids, target folder, folder anchor, request anchor) replaces the parameters of `ICollectionTreeService.MoveAsync`, and the service gets `DeleteAsync(nodeIds)`. Both refuse, with a failed `Result` and nothing saved, an empty or repeated id list, an unknown node, a collection root, and nodes of different parents. A move also refuses a target inside a moved folder, an anchor among the moved nodes, and name clashes. A move detaches all nodes and inserts each kind in front of its anchor.
8. The drag data carries the list of nodes. `CollectionsTreeViewModel.MoveAsync` takes it; the reload takes a list of ids to select, and `CollectionSearch.Apply` takes a set of ids to keep visible, so no moved item disappears behind an applied filter.
9. The question for several items is built by a small class of its own. `ConfirmationWindow` has a fixed height of 180, so it grows with its text or scrolls it.

### 4.5 Tests

- `TreeSelection`, parameterized: toggle, range up and down, range over mixed kinds, other parent, collection, Ctrl+A, collapse to one.
- `TreeMenu`, parameterized: one row of each kind, a selected row, an unselected row.
- `DropPlanner`, extended: groups of folders, of requests and mixed; each position; same parent and new parent; adjacent and separated selections; drop that changes nothing; target selected or inside a selected folder. Existing single-node cases stay.
- `CollectionTreeService`, extended: order kept; move to another collection; delete of mixed kinds; each refusal, with nothing saved; one save per operation.
- Delete question: one item over the limit of names, exactly at it, and long names.
- View model: selection after a move, filter active, delete confirmed, cancelled and failed, open tabs closed, F2 and Enter ignored with several rows.
- Headless view tests: Ctrl and Shift clicks, plain press keeps the selection until release, right click on selected and unselected rows, drop of two rows, Delete key with two rows, no request opened by a modified click with single-click opening on.

Manual, on Windows and on Linux (WSL): real drags of several rows, between collections too, with a filter applied, with tracking on, in light and dark theme; the delete question with long names.

## 5. PR 2: "Move to..."

### 5.1 Behaviour

- "Move to..." is in the menu of a folder or request, and of a multi-selection, in both display modes. Collections do not have it.
- It opens a dialog with a tree of all collections and their folders, without requests (D9). A filter on the tree does not shorten it.
- The moved folders and everything inside them are left out. The current parent is shown, because other folders can lie in it, and is marked "(current folder)".
- The dialog opens with the current parent selected and focused. The collections are open, and so is the way to the current parent and that folder.
- "Move" is disabled while the current parent is chosen, and while the chosen folder already uses one of the names; the dialog says which.
- The dialog can be resized. The save dialog shows the same tree, starting at the first collection, and can be resized too (D9).
- The items go to the end of their kind in the chosen folder. The folders above it are expanded, the moved items are selected and scrolled into view.
- Opened with Shift+F10, it moves items without a mouse.

### 5.2 Steps

1. `ViewModels/MoveDestinationViewModel`: the folders without the moved ones (`FolderPickerNodes`, which the save dialog uses too), the chosen one, the clash warning, `CanMove`. The clash check is shared with the service, so both give the same answer.
2. `Views/MoveDestinationWindow` and `Services/IMoveDestinationPicker` with its implementation, like the save destination picker: a successful `Result` with no value means cancelled. `Views/FolderPickerTree` is the tree of both dialogs. It takes Enter for itself, so it raises `Confirmed` when the dialog can be confirmed. The row styles of the Collections tree are in `Styles/FolderTreeStyles.axaml`, which both trees include.
3. `TreeMenu` gets the item; `CollectionsTreeViewModel` calls the picker and then the move of PR 1.
4. After the move, expand all folders above the target, also for when a filter is cleared, keep the moved items selected, scroll to the first of them and give it the keyboard focus, which is lost when the tree is built anew.

### 5.3 Tests

- `MoveDestinationViewModel`, parameterized: the folders shown for one request, one folder and a mixed selection; the open folders; the current parent; clash; nothing to choose.
- View model: chosen, cancelled, picker failed, move failed; expansion and selection afterwards.
- Headless: the menu item for each row kind and for several rows, the dialog's tree, its button states and keys, the accessibility check.

Manual: move between collections, into a deeply nested folder, with a filter applied, by keyboard only.

## 6. PR 3: single-collection display

### 6.1 Behaviour

- Settings gets a check box "Show one collection at a time", off by default. It applies when Settings is saved.
- When on, a combo box above the tree lists all collections. The tree shows the folders and requests of the chosen one at its top level; the collection itself has no row.
- A "..." button beside the combo opens the collection's menu: New collection, New folder, New request, Rename, Delete. Rename swaps the combo for the name box until Enter, Escape or loss of focus.
- "New folder" and "New request" in the toolbar act on the selected row, or on the collection root when nothing is selected.
- Dropping on the empty part of the tree moves the items to the end of the collection root, with a frame around the tree. Dropping before or after a top-level row also reaches the root, so a full tree needs no empty space.
- Another collection is not shown, so items reach it through "Move to...", not by drag.
- The filter searches the chosen collection only; the combo still lists every collection. Open tabs are still matched against all collections.
- Whatever selects a node in another collection switches the combo to it: tracking the active request, saving a tab, an import, a new collection, "Move to...". A request that the filter hides changes nothing, as today.
- Switching on keeps the collection of the selected row, else the remembered one, else the first. Switching off expands the collection that was shown. Deleting the shown collection shows the one that takes its place in the list, else the previous one. With no collections the combo and the menu button are disabled, except "New collection".
- Import and export preselect the shown collection.
- The choice of collection is remembered when the window closes.
- Expanded folders are remembered per collection while the app runs, as in the full tree.

### 6.2 Steps

1. Settings: `AppSettings.ShowSingleCollection` (key `ui.singleCollectionTree`) and `ShownCollectionId` (key `ui.shownCollectionId`; unreadable means none) in `AppSettingsStorage`; the check box in `SettingsViewModel` and `SettingsWindow`.
2. Refactor: split the load in `CollectionsTreeViewModel` into reading the collections and building the nodes from the cached list, so that choosing a collection needs no reload. Separate the shown collection nodes from `Roots` (the top-level rows), which become `TreeNodeViewModel`. Node lookups walk the collection nodes.
3. Fix the expansion state for a tree that shows part of the data: `TreeExpansionState` updates the ids of the shown nodes and keeps the others. Today a load replaces the whole set, which would forget the folders of a collection that is not shown.
4. `ViewModels/CollectionPickerViewModel`: choices (`CollectionChoice` already exists), the chosen one, which ignores `null`, and the shown collection node, whose rename and menu commands the header reuses.
5. `CollectionsTreeViewModel`: `SetDisplay(single, rememberedId)` (the remembered id counts on the first call only, like the View menu state in `WorkspaceLayoutViewModel.Apply`; not async, since nothing is read); `Reveal` and the load switch the shown collection; `SelectedCollectionId` and the create commands fall back to it. The collections last read and the rows built from them moved to `ViewModels/TreeContent`.
6. View: `Views/CollectionPickerView` (combo, name box, menu button, accessible names). `TreeContextMenu` opens for a row or for the shown collection. Presses outside tree rows must neither start a drag nor select a node. `TreeDragDrop` accepts the empty area in this mode.
7. `MainWindowViewModel` passes the setting to the sidebar before the first load, and stores the shown collection through `WorkspaceLayoutViewModel` with the other state saved at close.

### 6.3 Tests

- Settings storage round trip, with a missing and a broken id; settings view model.
- Tree view model, parameterized over both modes where the behaviour is shared: roots, switching the collection, create at the root, rename and delete of the shown collection, the fallback after delete, mode switch, expansion kept across a switch, `Reveal` into another collection (with and without a filter), "Move to..." into another collection, filter on the shown collection, open tabs kept.
- Headless: the combo keeps its choice after a reload and a rename, drop on the empty area, right click and drag on the header do nothing to the tree, the accessibility check.

Manual: restart with each mode, import into a collection that is not shown, tracking with Ctrl+Tab across collections, many collections and long names in a narrow sidebar.

## 7. Decisions (2026-11-30)

| # | Question | Decision |
|---|---|---|
| D1 | Ctrl or Shift click on a row with another parent | Ignored, with a message, so a built selection is not lost |
| D2 | Other actions with several rows selected | Delete all selected after one question, and "Move to..." (D5). Nothing else |
| D3 | Dropping several rows before or after a row, also within the same parent | Yes, like a single drag |
| D4 | A name already used in the target | The whole move is refused |
| D5 | Moving to another collection in single mode | A "Move to..." menu item with a folder picker |
| D6 | Filter in single mode | The chosen collection only |
| D7 | Tracking, save, import and "Move to..." into another collection | The combo switches to it |
| D8 | Form of the setting | Check box in Settings |
| D9 | Form of the folder picker of "Move to..." and of the save dialog (2026-12-01, after trying PR 2) | A tree without requests, not a list of paths, in dialogs that can be resized |

## 8. Out of scope

Moving or reordering collections, copying by drag or by menu, multi-select in the History list, reordering by keyboard ("Move to..." moves into a folder only).
