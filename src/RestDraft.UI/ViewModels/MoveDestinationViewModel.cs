using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.UI.Services;

namespace RestDraft.UI.ViewModels;

// The "Move to..." dialog: the tree of collections and folders, the chosen one, and whether the items can move into it.
public sealed class MoveDestinationViewModel : ViewModelBase, IFolderPickerViewModel
{
    private const string NoFolderMessage = "There is no other folder to move into.";

    private readonly SiblingNodes _moved;
    private readonly bool _hasOtherFolder;
    private FolderPickerNodeViewModel? _selectedFolder;

    public MoveDestinationViewModel(SiblingNodes moved, IReadOnlyList<Collection> collections)
    {
        _moved = moved;
        Roots = FolderPickerNodes.From(collections, moved);
        var all = Roots.SelectMany(root => root.SelfAndDescendants()).ToList();
        _selectedFolder = all.FirstOrDefault(node => node.IsCurrent);
        _hasOtherFolder = all.Any(node => !node.IsCurrent);
    }

    // The collections and their folders, without the moved folders and what those hold.
    public IReadOnlyList<FolderPickerNodeViewModel> Roots { get; }

    // At first the folder the items are in, so that a move needs another choice.
    public FolderPickerNodeViewModel? SelectedFolder
    {
        get => _selectedFolder;
        set
        {
            if (SetProperty(ref _selectedFolder, value))
            {
                RaisePropertyChanged(nameof(CanMove));
                RaisePropertyChanged(nameof(Warning));
            }
        }
    }

    public bool CanMove => TargetFolderId is not null;

    // Why there is nothing to move into, or why the chosen folder cannot take the items. Otherwise empty, also for the
    // current folder, which the tree marks as such.
    public string Warning
    {
        get
        {
            if (!_hasOtherFolder)
            {
                return NoFolderMessage;
            }

            if (SelectedFolder is not { IsCurrent: false } chosen)
            {
                return string.Empty;
            }

            var validation = _moved.ValidateNamesIn(chosen.Folder);
            return validation.IsSuccess ? string.Empty : ErrorMessageFormatter.Format(validation.Error!);
        }
    }

    // The folder to move into. Null while the items cannot be moved.
    public Guid? TargetFolderId
    {
        get
        {
            if (SelectedFolder is not { IsCurrent: false } chosen || !_moved.ValidateNamesIn(chosen.Folder).IsSuccess)
            {
                return null;
            }

            return chosen.Folder.Id;
        }
    }

    bool IFolderPickerViewModel.CanConfirm => CanMove;
}
