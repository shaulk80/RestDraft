using System.Windows.Input;

namespace RestDraft.UI.ViewModels;

// The context menu of the tree, as opened once: which items apply to the row it was opened on and to the selection,
// and the commands they run. With several rows selected, only what applies to all of them is offered.
public sealed class TreeMenu
{
    private readonly bool _isForSeveralRows;

    public TreeMenu(TreeNodeViewModel row, bool isForSeveralRows, ICommand deleteSelectionCommand)
    {
        Row = row;
        _isForSeveralRows = isForSeveralRows;
        DeleteCommand = isForSeveralRows ? deleteSelectionCommand : row.DeleteCommand;
    }

    // The row the menu was opened on.
    public TreeNodeViewModel Row { get; }

    public bool OffersOpen => !_isForSeveralRows && Row.IsRequest;

    public bool OffersNewCollection => !_isForSeveralRows && Row.IsCollection;

    // A new folder or request inside the row.
    public bool OffersNewChildren => !_isForSeveralRows && Row.CanContainChildren;

    public bool OffersDuplicate => !_isForSeveralRows && Row.IsRequest;

    public bool OffersRename => !_isForSeveralRows;

    public ICommand OpenCommand => Row.OpenCommand;

    public ICommand NewCollectionCommand => Row.NewCollectionCommand;

    public ICommand NewFolderCommand => Row.NewFolderCommand;

    public ICommand NewRequestCommand => Row.NewRequestCommand;

    public ICommand DuplicateCommand => Row.DuplicateCommand;

    public ICommand RenameCommand => Row.RenameCommand;

    // Deletes the row, or all selected rows.
    public ICommand DeleteCommand { get; }
}
