using System.Collections.ObjectModel;
using System.Windows.Input;
using RestDraft.Application.Collections;
using RestDraft.Application.Search;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.Commands;
using RestDraft.UI.Services;

namespace RestDraft.UI.ViewModels;

public sealed class CollectionsTreeViewModel : ViewModelBase
{
    private const string NewCollectionName = "New collection";

    private readonly ICollectionService _collections;
    private readonly IFolderService _folders;
    private readonly IRequestService _requests;
    private readonly ICollectionTreeService _tree;
    private readonly IConfirmationDialogs _confirmations;
    private readonly AsyncRelayCommand _newCollectionCommand;
    private readonly AsyncRelayCommand _newFolderCommand;
    private readonly AsyncRelayCommand _newRequestCommand;
    private readonly RelayCommand _renameSelectedCommand;
    private readonly AsyncRelayCommand _deleteSelectedCommand;
    private readonly RelayCommand _openSelectedCommand;
    private HashSet<Guid> _expandedIds = [];
    private IReadOnlyList<Collection> _allCollections = [];
    private bool _isShownFiltered;
    private bool _isFilteredEmpty;
    private TreeNodeViewModel? _selectedNode;
    private string _statusMessage = string.Empty;

    public CollectionsTreeViewModel(
        ICollectionService collections,
        IFolderService folders,
        IRequestService requests,
        ICollectionTreeService tree,
        IConfirmationDialogs confirmations)
    {
        _collections = collections;
        _folders = folders;
        _requests = requests;
        _tree = tree;
        _confirmations = confirmations;
        Search = new SearchViewModel(ApplySearchAsync);
        _newCollectionCommand = new AsyncRelayCommand(CreateCollectionAsync, () => true);
        _newFolderCommand = new AsyncRelayCommand(CreateFolderInSelectedAsync, () => SelectedNode is not null);
        _newRequestCommand = new AsyncRelayCommand(CreateRequestInSelectedAsync, () => SelectedNode is not null);
        _renameSelectedCommand = new RelayCommand(RenameSelected, () => true);
        _deleteSelectedCommand = new AsyncRelayCommand(DeleteSelectedAsync, () => true);
        _openSelectedCommand = new RelayCommand(OpenSelected, () => true);
    }

    public event Action<Guid>? RequestOpenRequested;

    // A request was just created here. It is to be opened, and then named in the tree.
    public event Action<Guid>? RequestCreated;

    // The user finished naming a new request with the keyboard, so the URL is what comes next.
    public event EventHandler? UrlFocusRequested;

    // A node was selected by Reveal and should be scrolled into view, even if it was selected already.
    public event Action<TreeNodeViewModel>? NodeRevealed;

    public event EventHandler? TreeChanged;

    public ObservableCollection<CollectionNodeViewModel> Roots { get; } = [];

    // The search popup edits this. The tree shows what the applied filter finds.
    public SearchViewModel Search { get; }

    // True when a filter is applied and finds nothing, so the empty tree can say why.
    public bool IsFilteredEmpty
    {
        get => _isFilteredEmpty;
        private set => SetProperty(ref _isFilteredEmpty, value);
    }

    public TreeNodeViewModel? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (SetProperty(ref _selectedNode, value))
            {
                _newFolderCommand.RaiseCanExecuteChanged();
                _newRequestCommand.RaiseCanExecuteChanged();
            }
        }
    }

    // Whether there is any collection, even if a filter hides all of them.
    public bool HasCollections => _allCollections.Count > 0;

    // The collection that holds the selected node, or null when nothing is selected.
    public Guid? SelectedCollectionId
    {
        get
        {
            var selectedId = SelectedNode?.Id;
            return Roots.FirstOrDefault(root => root.Id == selectedId || Flatten(root).Any(node => node.Id == selectedId))?.Id;
        }
    }

    // From the settings. A single click on a request opens it. Otherwise it takes a double-click.
    public bool OpensOnSingleClick { get; set; }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public ICommand NewCollectionCommand => _newCollectionCommand;

    // The toolbar buttons create inside the selected node (next to it, for a request). They need a selection.
    public ICommand NewFolderCommand => _newFolderCommand;

    public ICommand NewRequestCommand => _newRequestCommand;

    // Keyboard shortcuts act on the selected node. They do nothing when nothing is selected.
    public ICommand RenameSelectedCommand => _renameSelectedCommand;

    public ICommand DeleteSelectedCommand => _deleteSelectedCommand;

    public ICommand OpenSelectedCommand => _openSelectedCommand;

    // While a filter is applied every node is open, so the matches can be seen. The open nodes the user chose are kept
    // aside and come back when the filter is cleared.
    public bool WasExpanded(Guid id)
    {
        return Search.IsActive || _expandedIds.Contains(id);
    }

    // A node that is shown. A request the filter hides has none.
    public RequestNodeViewModel? FindRequest(Guid requestId)
    {
        return AllNodes().OfType<RequestNodeViewModel>().FirstOrDefault(node => node.Id == requestId);
    }

    // Selects a shown node and expands what holds it. An id without a node leaves the tree as it is.
    public TreeNodeViewModel? Reveal(Guid nodeId)
    {
        var node = AllNodes().FirstOrDefault(candidate => candidate.Id == nodeId);
        if (node is null)
        {
            return null;
        }

        for (var parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            parent.IsExpanded = true;
        }

        SelectedNode = node;
        NodeRevealed?.Invoke(node);
        return node;
    }

    public void BeginRenameOfNew(Guid requestId)
    {
        Reveal(requestId)?.BeginRenameOfNewRequest();
    }

    // The tree shows only what the filter finds, so the open tabs are matched against all requests, not the shown ones.
    public string? FindRequestName(Guid requestId)
    {
        return CollectionSet.FindRequest(_allCollections, requestId)?.Name;
    }

    // The selected node is kept after the reload, and kept visible even if the filter does not match it. That is what
    // the user has just created, renamed or saved.
    public Task ReloadAsync(Guid? selectId = null, Guid? expandId = null)
    {
        return LoadAsync(selectId, expandId, selectId);
    }

    private Task ApplySearchAsync()
    {
        return LoadAsync(SelectedNode?.Id, null, null);
    }

    private async Task LoadAsync(Guid? selectId, Guid? expandId, Guid? keepVisibleId)
    {
        if (!_isShownFiltered)
        {
            _expandedIds = AllNodes().Where(node => node.IsExpanded).Select(node => node.Id).ToHashSet();
        }

        if (expandId is { } parentId)
        {
            _expandedIds.Add(parentId);
        }

        var loaded = await _collections.ListAsync(CancellationToken.None);
        if (!loaded.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(loaded.Error!);
            return;
        }

        _allCollections = loaded.Value!;
        Roots.Clear();
        foreach (var collection in CollectionSearch.Apply(_allCollections, Search.Filter, keepVisibleId))
        {
            Roots.Add(new CollectionNodeViewModel(this, collection));
        }

        _isShownFiltered = Search.IsActive;
        IsFilteredEmpty = Search.IsActive && Roots.Count == 0;
        SelectedNode = selectId is { } id ? AllNodes().FirstOrDefault(node => node.Id == id) : null;
        StatusMessage = string.Empty;
        TreeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void OpenRequest(Guid requestId)
    {
        RequestOpenRequested?.Invoke(requestId);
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

        await ReloadAsync(node.Id);
    }

    // Nothing is deleted unless the user confirms. Open tabs of a deleted request are closed by the window.
    public async Task DeleteAsync(TreeNodeViewModel node)
    {
        var confirmed = await _confirmations.ConfirmAsync(
            ConfirmationRequest.Delete($"Delete '{node.Name}'? Its contents and any unsaved edits in open tabs are lost. This cannot be undone."),
            CancellationToken.None);
        if (!confirmed)
        {
            return;
        }

        var result = await DeleteNodeAsync(node);
        if (!result.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(result.Error!);
            return;
        }

        await ReloadAsync();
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
    }

    public async Task MoveAsync(TreeNodeViewModel source, TreeNodeViewModel target, DropPosition position)
    {
        if (source.Id == target.Id)
        {
            return;
        }

        if (source is CollectionNodeViewModel)
        {
            StatusMessage = "Collections cannot be moved.";
            return;
        }

        if (DropPlanner.Plan(source, target, position) is not { } plan)
        {
            return;
        }

        var result = await _tree.MoveAsync(source.Id, plan.TargetFolderId, plan.BeforeNodeId, CancellationToken.None);
        if (!result.IsSuccess)
        {
            StatusMessage = ErrorMessageFormatter.Format(result.Error!);
            return;
        }

        await ReloadAsync(source.Id, plan.ExpandId);
    }

    // The keys also reach the tree while a rename box has focus, where Delete and Enter belong to the box.
    private void RenameSelected()
    {
        if (SelectedNode is { IsEditing: false } node)
        {
            node.BeginRename();
        }
    }

    private async Task DeleteSelectedAsync()
    {
        if (SelectedNode is { IsEditing: false } node)
        {
            await DeleteAsync(node);
        }
    }

    private void OpenSelected()
    {
        if (SelectedNode is RequestNodeViewModel { IsEditing: false } request)
        {
            OpenRequest(request.Id);
        }
    }

    private async Task CreateFolderInSelectedAsync()
    {
        if (SelectedNode is { } node)
        {
            await CreateFolderAsync(node);
        }
    }

    private async Task CreateRequestInSelectedAsync()
    {
        if (SelectedNode is { } node)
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

        await ReloadAsync(result.Value);
        SelectedNode?.BeginRename();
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

    private IEnumerable<TreeNodeViewModel> AllNodes()
    {
        return Roots.SelectMany(root => Flatten(root));
    }

    private static IEnumerable<TreeNodeViewModel> Flatten(TreeNodeViewModel node)
    {
        return [node, .. node.Children.SelectMany(child => Flatten(child))];
    }
}
