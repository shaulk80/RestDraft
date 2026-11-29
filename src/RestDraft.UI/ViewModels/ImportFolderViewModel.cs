using RestDraft.Application.Exchange;
using RestDraft.Domain.Collections;

namespace RestDraft.UI.ViewModels;

// Which folder of the chosen collection an import goes into: its root, a folder that it has, or a new one.
public sealed class ImportFolderViewModel : ViewModelBase
{
    private readonly string _suggestedName;
    private ImportFolderMode _mode = ImportFolderMode.Root;
    private IReadOnlyList<FolderPath> _folders = [];
    private FolderPath? _selectedFolder;
    private string _newName;

    // suggestedName is offered for a new folder, with a number if the collection already has that name.
    public ImportFolderViewModel(string suggestedName)
    {
        _suggestedName = suggestedName;
        _newName = suggestedName;
    }

    // The user chose something else.
    public event EventHandler? Changed;

    public bool IsRoot
    {
        get => _mode == ImportFolderMode.Root;
        set => Choose(ImportFolderMode.Root, value);
    }

    public bool IsExisting
    {
        get => _mode == ImportFolderMode.Existing;
        set => Choose(ImportFolderMode.Existing, value);
    }

    public bool IsNew
    {
        get => _mode == ImportFolderMode.New;
        set => Choose(ImportFolderMode.New, value);
    }

    public IReadOnlyList<FolderPath> Folders
    {
        get => _folders;
        private set
        {
            if (SetProperty(ref _folders, value))
            {
                RaisePropertyChanged(nameof(HasFolders));
            }
        }
    }

    public bool HasFolders => Folders.Count > 0;

    // A list that is replaced reports no selection for a moment. That is not a choice, so null is ignored.
    public FolderPath? SelectedFolder
    {
        get => _selectedFolder;
        set
        {
            if (value is not null && SetProperty(ref _selectedFolder, value))
            {
                RaiseChanged();
            }
        }
    }

    public string NewName
    {
        get => _newName;
        set
        {
            if (SetProperty(ref _newName, value ?? string.Empty))
            {
                RaiseChanged();
            }
        }
    }

    public ImportFolder Choice()
    {
        return _mode switch
        {
            ImportFolderMode.Existing when _selectedFolder is { } selected => new ExistingImportFolder(selected.Folder.Id),
            ImportFolderMode.New => new NewImportFolder(NewName),
            _ => new RootImportFolder(),
        };
    }

    // Starts again at the root, with the folders of another collection. Changed is not raised, because the caller has
    // changed the collection and knows.
    public void Show(Collection? collection)
    {
        _mode = ImportFolderMode.Root;
        Folders = collection is null ? [] : FolderTree.PathsBelow(collection.Root).ToList();
        _selectedFolder = Folders.Count > 0 ? Folders[0] : null;
        _newName = collection is null ? _suggestedName : ChildNameRules.NextAvailableName(_suggestedName, collection.Root);
        RaiseModeChanged();
        RaisePropertyChanged(nameof(SelectedFolder));
        RaisePropertyChanged(nameof(NewName));
    }

    // A radio button also reports that it was cleared. Only the one that was set counts.
    private void Choose(ImportFolderMode mode, bool isChosen)
    {
        if (!isChosen || _mode == mode)
        {
            return;
        }

        _mode = mode;
        RaiseModeChanged();
        RaiseChanged();
    }

    private void RaiseModeChanged()
    {
        RaisePropertyChanged(nameof(IsRoot));
        RaisePropertyChanged(nameof(IsExisting));
        RaisePropertyChanged(nameof(IsNew));
    }

    private void RaiseChanged()
    {
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
