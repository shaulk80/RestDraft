using System.Windows.Input;

namespace RestDraft.UI.ViewModels;

// The context menu of the tree, as opened once: which items apply to the row it was opened on and to the selection,
// and the commands they run. With several rows selected, only what applies to all of them is offered.
public sealed class TreeMenu
{
    private readonly bool _isForSeveralRows;

    public TreeMenu(TreeNodeViewModel row, bool isForSeveralRows, ICommand deleteSelectionCommand, ICommand moveSelectionCommand)
    {
        Row = row;
        _isForSeveralRows = isForSeveralRows;
        DeleteCommand = isForSeveralRows ? deleteSelectionCommand : row.DeleteCommand;
        MoveCommand = moveSelectionCommand;
    }

    // The row the menu was opened on.
    public TreeNodeViewModel Row { get; }

    public bool OffersOpen => !_isForSeveralRows && Row.IsRequest;

    public bool OffersNewCollection => !_isForSeveralRows && Row.IsCollection;

    // A new folder or request inside the row.
    public bool OffersNewChildren => !_isForSeveralRows && Row.CanContainChildren;

    public bool OffersDuplicate => !_isForSeveralRows && Row.IsRequest;

    public bool OffersRename => !_isForSeveralRows;

    // Collections stay where they are. Several selected rows never include one.
    public bool OffersMove => !Row.IsCollection;

    public ICommand OpenCommand => Row.OpenCommand;

    public ICommand NewCollectionCommand => Row.NewCollectionCommand;

    public ICommand NewFolderCommand => Row.NewFolderCommand;

    public ICommand NewRequestCommand => Row.NewRequestCommand;

    public ICommand DuplicateCommand => Row.DuplicateCommand;

    public ICommand RenameCommand => Row.RenameCommand;

    // Asks for a folder and moves the selected rows into it. The row the menu was opened on is one of them.
    public ICommand MoveCommand { get; }

    // Deletes the row, or all selected rows.
    public ICommand DeleteCommand { get; }
}
