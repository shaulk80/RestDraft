using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.UI.Services;

namespace RestDraft.UI.ViewModels;

// The "Move to..." dialog: the folders the moved items can go into, the chosen one, and whether it takes them.
public sealed class MoveDestinationViewModel : ViewModelBase
{
    private const string NoFolderMessage = "There is no other folder to move into.";

    private readonly SiblingNodes _moved;
    private FolderChoice? _selectedFolder;

    public MoveDestinationViewModel(SiblingNodes moved, IReadOnlyList<Collection> collections)
    {
        _moved = moved;
        Folders = FolderChoices.From(collections).Where(CanBeOffered).ToList();
    }

    public IReadOnlyList<FolderChoice> Folders { get; }

    // Nothing is chosen at first, so that a move needs a choice.
    public FolderChoice? SelectedFolder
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

    // Why there is nothing to move into, or why the chosen folder cannot take the items. Otherwise empty.
    public string Warning
    {
        get
        {
            if (Folders.Count == 0)
            {
                return NoFolderMessage;
            }

            if (SelectedFolder is not { } choice)
            {
                return string.Empty;
            }

            var validation = _moved.ValidateNamesIn(choice.Folder);
            return validation.IsSuccess ? string.Empty : ErrorMessageFormatter.Format(validation.Error!);
        }
    }

    // The folder to move into. Null while the items cannot be moved.
    public Guid? TargetFolderId
    {
        get
        {
            if (SelectedFolder is not { } choice || !_moved.ValidateNamesIn(choice.Folder).IsSuccess)
            {
                return null;
            }

            return choice.FolderId;
        }
    }

    // Not the folder the items are in, and not a moved folder or one inside it.
    private bool CanBeOffered(FolderChoice choice)
    {
        return choice.FolderId != _moved.Parent.Id && !_moved.Holds(choice.FolderId);
    }
}
