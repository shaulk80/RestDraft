using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.Commands;
using RestDraft.UI.Services;

namespace RestDraft.UI.ViewModels;

public sealed class CollectionsTreeViewModel : ViewModelBase
{
    private const string NewCollectionName = "New collection";
    private const string DifferentParentMessage = "Only items in the same folder can be selected together.";

    private readonly ICollectionService _collections;
    private readonly IFolderService _folders;
    private readonly IRequestService _requests;
    private readonly ICollectionTreeService _tree;
    private readonly IConfirmationDialogs _confirmations;
    private readonly IMoveDestinationPicker _moveDestinations;
    private readonly AsyncRelayCommand _newCollectionCommand;
    private readonly AsyncRelayCommand _newFolderCommand;
    private readonly AsyncRelayCommand _newRequestCommand;
    private readonly RelayCommand _renameSelectedCommand;
    private readonly AsyncRelayCommand _deleteSelectedCommand;
    private readonly AsyncRelayCommand _moveSelectedCommand;
    private readonly RelayCommand _openSelectedCommand;
    private readonly TreeContent _content;
    private bool _isFilteredEmpty;
    private string _statusMessage = string.Empty;

    public CollectionsTreeViewModel(
        ICollectionService collections,
        IFolderService folders,
        IRequestService requests,
        ICollectionTreeService tree,
        IConfirmationDialogs confirmations,
        IMoveDestinationPicker moveDestinations)
    {
        _collections = collections;
        _folders = folders;
        _requests = requests;
        _tree = tree;
        _confirmations = confirmations;
        _moveDestinations = moveDestinations;
        Search = new SearchViewModel(ApplySearchAsync);
        Picker = new CollectionPickerViewModel(ShowChosenCollection);
        _content = new TreeContent(this, Picker);
        _newCollectionCommand = new AsyncRelayCommand(CreateCollectionAsync, () => true);
        _newFolderCommand = new AsyncRelayCommand(CreateFolderInSelectedAsync, HasOnePlaceToCreateIn);
        _newRequestCommand = new AsyncRelayCommand(CreateRequestInSelectedAsync, HasOnePlaceToCreateIn);
        _renameSelectedCommand = new RelayCommand(RenameSelected, () => true);
        _deleteSelectedCommand = new AsyncRelayCommand(DeleteSelectedAsync, () => true);
        _moveSelectedCommand = new AsyncRelayCommand(MoveSelectedToChosenFolderAsync, () => true);
        _openSelectedCommand = new RelayCommand(OpenSelected, () => true);
        Selection.PropertyChanged += OnSelectionChanged;
    }

    public event Action<Guid>? RequestOpenRequested;

    // A request was just created here. It is to be opened, and then named in the tree.
    public event Action<Guid>? RequestCreated;

    // A request was just duplicated here. The copy is to be opened, and then renamed in the tree.
    public event Action<Guid>? RequestDuplicated;

    // The user finished naming a new request with the keyboard, so the URL is what comes next.
    public event EventHandler? UrlFocusRequested;

    // A node was selected from here, by Reveal or after "Move to...", and should be scrolled into view, even if it was
    // selected already.
    public event Action<TreeNodeViewModel>? NodeRevealed;

    // After "Move to..." the keyboard goes on from a moved row. The row it was on is gone with the old tree.
    public event Action<TreeNodeViewModel>? RowFocusRequested;

    public event EventHandler? TreeChanged;

    // The top-level rows: the collections, or, with one collection shown at a time, what that one holds.
    public ObservableCollection<TreeNodeViewModel> Roots => _content.Rows;

    // The list of collections above the tree, for showing one at a time.
    public CollectionPickerViewModel Picker { get; }

    // The search popup edits this. The tree shows what the applied filter finds.
    public SearchViewModel Search { get; }

    // True when a filter is applied and finds nothing, so the empty tree can say why.
    public bool IsFilteredEmpty
    {
        get => _isFilteredEmpty;
        private set => SetProperty(ref _isFilteredEmpty, value);
    }

    public TreeSelection Selection { get; } = new();

    // The primary row of the selection, which toolbar and keyboard actions start from.
    public TreeNodeViewModel? SelectedNode
    {
        get => Selection.Primary;
        set => Selection.Primary = value;
    }

    // Whether there is any collection, even if a filter hides all of them.
    public bool HasCollections => _content.Collections.Count > 0;

    // The collection that holds the selected node. With nothing selected it is the shown collection, or null while the
    // whole tree is shown.
    public Guid? SelectedCollectionId
    {
        get
        {
            var node = CreationTarget;
            return node?.Ancestors().LastOrDefault(node).Id;
        }
    }

    // The collection to return to at the next start.
    public Guid? ShownCollectionId => Picker.CollectionId;

    // From the settings. A single click on a request opens it. Otherwise it takes a double-click.
    public bool OpensOnSingleClick { get; set; }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public ICommand NewCollectionCommand => _newCollectionCommand;

    // The toolbar buttons create inside the selected node (next to it, for a request), or, with nothing selected, in the
    // shown collection. They do nothing for several rows.
    public ICommand NewFolderCommand => _newFolderCommand;

    public ICommand NewRequestCommand => _newRequestCommand;

    // Keyboard shortcuts act on the selection and do nothing without one. Of the three, only Delete works on several rows.
    public ICommand RenameSelectedCommand => _renameSelectedCommand;

    public ICommand DeleteSelectedCommand => _deleteSelectedCommand;

    public ICommand OpenSelectedCommand => _openSelectedCommand;

    // Applies the setting. The remembered collection counts on the first call only. The selected rows stay selected, as
    // far as they still have a row.
    public void SetDisplay(bool showsOneCollection, Guid? rememberedCollectionId)
    {
        Picker.Restore(rememberedCollectionId);
        if (showsOneCollection == Picker.IsShown)
        {
            return;
        }

        var selectedIds = SelectedIds();
        Guid? expandId = null;
        if (showsOneCollection)
        {
            Picker.TurnOn(_content.Collections, SelectedCollectionId);
        }
        else
        {
            // The collection that was shown stays in view.
            expandId = Picker.CollectionId;
            Picker.TurnOff();
        }

        Build(selectedIds, expandId, selectedIds.ToHashSet());
    }

    public bool WasExpanded(Guid id)
    {
        return _content.IsExpanded(id, Search.IsActive);
    }

    // A node that is shown. A request the filter hides, or one of a collection that is not shown, has none.
    public RequestNodeViewModel? FindRequest(Guid requestId)
    {
        return _content.FindRow(requestId) as RequestNodeViewModel;
    }

    // Selects a node and expands what holds it, after choosing its collection if one is shown at a time. An id that gets
    // no row, such as one the filter hides, leaves the tree as it is.
    public TreeNodeViewModel? Reveal(Guid nodeId)
    {
        if (_content.OtherCollectionThatShows(nodeId, Search.Filter) is { } collectionId)
        {
            ShowCollection(collectionId);
        }

        var node = _content.FindRow(nodeId);
        if (node is null)
        {
            return null;
        }

        foreach (var parent in node.Ancestors())
        {
            parent.IsExpanded = true;
        }

        Selection.SelectOnly(node);
        NodeRevealed?.Invoke(node);
        return node;
    }

    public void BeginRenameOfNew(Guid requestId)
    {
        Reveal(requestId)?.BeginRenameOfNewRequest();
    }

    // Starts the plain rename, as from the menu or F2. A node that gets no row, such as one the filter hides, starts none.
    public void BeginRename(Guid nodeId)
    {
        Reveal(nodeId)?.BeginRename();
    }

    // The tree shows only what the filter finds, so the open tabs are matched against all requests, not the shown ones.
    public string? FindRequestName(Guid requestId)
    {
        return CollectionSet.FindRequest(_content.Collections, requestId)?.Name;
    }

    // The node with the id is selected after the reload, and kept visible even if the filter does not match it. That is
    // what the user has just created, renamed or saved.
    public Task ReloadAsync(Guid? selectId = null, Guid? expandId = null)
    {
        return ReloadSelectingAsync(selectId is { } id ? [id] : [], expandId);
    }

    private Task<bool> ReloadSelectingAsync(IReadOnlyList<Guid> selectIds, Guid? expandId)
    {
        return LoadAsync(selectIds, expandId, selectIds.ToHashSet());
    }

    // The selected rows stay selected, as far as the filter shows them.
    private async Task ApplySearchAsync()
    {
        await LoadAsync(SelectedIds(), null, new HashSet<Guid>());
    }

    // False when the collections could not be read, so the tree still shows what it showed.
    private async Task<bool> LoadAsync(IReadOnlyList<Guid> selectIds, Guid? expandId, IReadOnlySet<Guid> keepVisibleIds)
    {
        var loaded = await _collections.ListAsync(CancellationToken.None);
        if (!loaded.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(loaded.Error!);
            return false;
        }

        _content.Take(loaded.Value!, selectIds.Count > 0 ? selectIds[0] : null);
        Build(selectIds, expandId, keepVisibleIds);
        StatusMessage = string.Empty;
        TreeChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    // Builds the rows from the collections last read, and selects those with the ids.
    private void Build(IReadOnlyList<Guid> selectIds, Guid? expandId, IReadOnlySet<Guid> keepVisibleIds)
    {
        Selection.SelectOnly(null);
        _content.Build(Search.Filter, keepVisibleIds, expandId);
        IsFilteredEmpty = Search.IsActive && Roots.Count == 0;
        Selection.Select(_content.AllRows().Where(node => selectIds.Contains(node.Id)).ToList());
        // The shown collection is a place to create in, so the toolbar depends on it too.
        RaiseCanCreateChanged();
    }

    private void ShowChosenCollection(Guid collectionId)
    {
        ShowCollection(collectionId);
        StatusMessage = string.Empty;
    }

    // Shows another collection without reading anew. A rename in the header ends, as when the focus leaves it.
    private void ShowCollection(Guid collectionId)
    {
        var renamed = Picker.Collection is { IsEditing: true } collection ? collection : null;
        Picker.Choose(collectionId);
        Build([], null, new HashSet<Guid>());
        renamed?.CommitRenameCommand.Execute(null);
    }

    public void OpenRequest(Guid requestId)
    {
        RequestOpenRequested?.Invoke(requestId);
    }

    // Ctrl+click and Ctrl+Space.
    public void ToggleSelection(TreeNodeViewModel node)
    {
        ReportIgnoredSelection(Selection.Toggle(node));
    }

    // Shift+click.
    public void SelectRange(TreeNodeViewModel node)
    {
        ReportIgnoredSelection(Selection.SelectRange(node));
    }

    // A press on a row that was released without a drag. A selected row becomes the only one, and with the single-click
    // setting on, a request is opened.
    public void ClickRow(TreeNodeViewModel node)
    {
        if (Selection.Contains(node))
        {
            Selection.SelectOnly(node);
        }

        if (OpensOnSingleClick && node is RequestNodeViewModel)
        {
            OpenRequest(node.Id);
        }
    }

    // The menu for a row. A row that is not selected becomes the only selected one; on a selected row all stay.
    public TreeMenu OpenMenu(TreeNodeViewModel row)
    {
        if (!Selection.Contains(row))
        {
            Selection.SelectOnly(row);
        }

        return new TreeMenu(row, Selection.IsMultiple, _deleteSelectedCommand, _moveSelectedCommand);
    }

    // The menu of the shown collection, which has no row to open it on. Null without a shown collection.
    public TreeMenu? OpenCollectionMenu()
    {
        return Picker.Collection is { } collection
            ? new TreeMenu(collection, false, _deleteSelectedCommand, _moveSelectedCommand)
            : null;
    }

    // Enter commits like leaving the box does. After the name of a new request it also asks for the URL, whether the
    // name was accepted or refused, because the rename is over in both cases.
    public async Task AcceptRenameAsync(TreeNodeViewModel node)
    {
        var wasNamingNewRequest = node.IsNamingNewRequest;
        await CommitRenameAsync(node);
        if (wasNamingNewRequest)
        {
            UrlFocusRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public void CancelRename(TreeNodeViewModel node)
    {
        var wasNamingNewRequest = node.IsNamingNewRequest;
        node.EndRename();
        if (wasNamingNewRequest)
        {
            UrlFocusRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    // Enter and losing the focus both commit. The second call finds the rename already over and does nothing,
    // which also keeps Escape (cancel, then focus lost) from committing.
    public async Task CommitRenameAsync(TreeNodeViewModel node)
    {
        if (!node.IsEditing)
        {
            return;
        }

        var name = node.EditName.Trim();
        node.EndRename();
        if (name.Length == 0 || name == node.Name)
        {
            return;
        }

        var result = await RenameNodeAsync(node, name);
        if (!result.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(result.Error!);
            return;
        }

        // The shown collection has no row to select, so its rename leaves the selection as it is.
        var selectIds = node.IsCollection && Picker.IsShown ? SelectedIds() : [node.Id];
        await ReloadSelectingAsync(selectIds, null);
    }

    // Nothing is deleted unless the user confirms. Open tabs of a deleted request are closed by the window.
    public Task DeleteAsync(TreeNodeViewModel node)
    {
        return DeleteAfterConfirmationAsync([node.Name], () => DeleteNodeAsync(node));
    }

    public async Task CreateFolderAsync(TreeNodeViewModel parent)
    {
        var result = await _folders.CreateAsync(parent.DropFolderId, CancellationToken.None);
        if (!result.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(result.Error!);
            return;
        }

        await ReloadAsync(result.Value, parent.Id);
        SelectedNode?.BeginRename();
    }

    public async Task CreateRequestAsync(TreeNodeViewModel parent)
    {
        var result = await _requests.CreateAsync(parent.DropFolderId, CancellationToken.None);
        if (!result.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(result.Error!);
            return;
        }

        var requestId = result.Value;
        await ReloadAsync(requestId, parent.Id);
        RequestCreated?.Invoke(requestId);
    }

    public async Task DuplicateAsync(TreeNodeViewModel request)
    {
        var result = await _requests.DuplicateAsync(request.Id, CancellationToken.None);
        if (!result.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(result.Error!);
            return;
        }

        await ReloadAsync(result.Value);
        RequestDuplicated?.Invoke(result.Value);
    }

    // The sources share one parent and are in tree order. After the move they are selected.
    public async Task MoveAsync(IReadOnlyList<TreeNodeViewModel> sources, TreeNodeViewModel target, DropPosition position)
    {
        if (sources.Contains(target))
        {
            return;
        }

        if (sources.Any(source => source.IsCollection))
        {
            StatusMessage = "Collections cannot be moved.";
            return;
        }

        if (DropPlanner.Plan(sources, target, position) is not { } plan)
        {
            return;
        }

        var ids = sources.Select(source => source.Id).ToList();
        var move = new NodeMove(ids, plan.TargetFolderId, plan.BeforeFolderId, plan.BeforeRequestId);
        await MoveAndSelectAsync(move, plan.ExpandId);
    }

    // The menu's "Move to...": asks for a folder and moves the selected rows to the end of it.
    private async Task MoveSelectedToChosenFolderAsync()
    {
        var nodes = Selection.InTreeOrder();
        if (nodes.Count == 0 || nodes.Any(node => node.IsCollection))
        {
            return;
        }

        var ids = nodes.Select(node => node.Id).ToList();
        var picked = await _moveDestinations.PickAsync(ids, CancellationToken.None);
        if (!picked.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(picked.Error!);
            return;
        }

        if (picked.Value is { } folderId && await MoveAndSelectAsync(new NodeMove(ids, folderId), null))
        {
            ShowSelection();
        }
    }

    // Moves the items and builds the tree anew with them selected. False when that did not happen.
    private async Task<bool> MoveAndSelectAsync(NodeMove move, Guid? expandId)
    {
        var result = await _tree.MoveAsync(move, CancellationToken.None);
        if (!result.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(result.Error!);
            return false;
        }

        return await ReloadSelectingAsync(move.NodeIds, expandId);
    }

    // Opens everything above the selected rows, which share one parent, so they can be seen, also after a filter is
    // cleared. The view then scrolls to the first of them and focuses it.
    private void ShowSelection()
    {
        if (SelectedNode is not { } node)
        {
            return;
        }

        foreach (var parent in node.Ancestors())
        {
            parent.IsExpanded = true;
            _content.KeepOpen(parent.Id);
        }

        NodeRevealed?.Invoke(node);
        RowFocusRequested?.Invoke(node);
    }

    // The keys also reach the tree while a rename box has focus, where Delete and Enter belong to the box.
    private void RenameSelected()
    {
        if (!Selection.IsMultiple && SelectedNode is { IsEditing: false } node)
        {
            node.BeginRename();
        }
    }

    private async Task DeleteSelectedAsync()
    {
        if (Selection.IsMultiple)
        {
            await DeleteSeveralAsync(Selection.InTreeOrder());
        }
        else if (SelectedNode is { IsEditing: false } node)
        {
            await DeleteAsync(node);
        }
    }

    private Task DeleteSeveralAsync(IReadOnlyList<TreeNodeViewModel> nodes)
    {
        var names = nodes.Select(node => node.Name).ToList();
        var ids = nodes.Select(node => node.Id).ToList();
        return DeleteAfterConfirmationAsync(names, () => _tree.DeleteAsync(ids, CancellationToken.None));
    }

    private async Task DeleteAfterConfirmationAsync(IReadOnlyList<string> names, Func<Task<Result>> delete)
    {
        var confirmed = await _confirmations.ConfirmAsync(
            ConfirmationRequest.Delete(DeleteQuestion.For(names)),
            CancellationToken.None);
        if (!confirmed)
        {
            return;
        }

        var result = await delete();
        if (!result.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(result.Error!);
            return;
        }

        await ReloadAsync();
    }

    private void OpenSelected()
    {
        if (!Selection.IsMultiple && SelectedNode is RequestNodeViewModel { IsEditing: false } request)
        {
            OpenRequest(request.Id);
        }
    }

    // The selected row, or else the shown collection.
    private TreeNodeViewModel? CreationTarget => SelectedNode ?? Picker.Collection;

    private bool HasOnePlaceToCreateIn()
    {
        return CreationTarget is not null && !Selection.IsMultiple;
    }

    private List<Guid> SelectedIds()
    {
        return Selection.InTreeOrder().Select(node => node.Id).ToList();
    }

    private void ReportIgnoredSelection(bool isAccepted)
    {
        if (!isAccepted)
        {
            StatusMessage = DifferentParentMessage;
        }
    }

    private void OnSelectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Only for a new primary row: the tree collapses its selection to that row each time it is told about it.
        if (e.PropertyName == nameof(TreeSelection.Primary))
        {
            RaisePropertyChanged(nameof(SelectedNode));
        }

        RaiseCanCreateChanged();
    }

    private void RaiseCanCreateChanged()
    {
        _newFolderCommand.RaiseCanExecuteChanged();
        _newRequestCommand.RaiseCanExecuteChanged();
    }

    private async Task CreateFolderInSelectedAsync()
    {
        if (CreationTarget is { } node)
        {
            await CreateFolderAsync(node);
        }
    }

    private async Task CreateRequestInSelectedAsync()
    {
        if (CreationTarget is { } node)
        {
            await CreateRequestAsync(node);
        }
    }

    private async Task CreateCollectionAsync()
    {
        var result = await _collections.CreateAsync(NewCollectionName, CancellationToken.None);
        if (!result.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(result.Error!);
            return;
        }

        // Its row is selected, or, with one collection shown at a time, it is shown and named in the header.
        if (await ReloadSelectingAsync([result.Value], null))
        {
            (SelectedNode ?? Picker.Collection)?.BeginRename();
        }
    }

    private Task<Result> RenameNodeAsync(TreeNodeViewModel node, string name)
    {
        return node switch
        {
            CollectionNodeViewModel => _collections.RenameAsync(node.Id, name, CancellationToken.None),
            FolderNodeViewModel => _folders.RenameAsync(node.Id, name, CancellationToken.None),
            RequestNodeViewModel => _requests.RenameAsync(node.Id, name, CancellationToken.None),
            _ => Task.FromResult(Result.Failure(ResultErrors.Validation("This item cannot be renamed."))),
        };
    }

    private Task<Result> DeleteNodeAsync(TreeNodeViewModel node)
    {
        return node switch
        {
            CollectionNodeViewModel => _collections.DeleteAsync(node.Id, CancellationToken.None),
            FolderNodeViewModel => _folders.DeleteAsync(node.Id, CancellationToken.None),
            RequestNodeViewModel => _requests.DeleteAsync(node.Id, CancellationToken.None),
            _ => Task.FromResult(Result.Failure(ResultErrors.Validation("This item cannot be deleted."))),
        };
    }
}
