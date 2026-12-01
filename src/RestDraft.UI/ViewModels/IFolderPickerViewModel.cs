namespace RestDraft.UI.ViewModels;

// What the view model of a dialog gives the tree in which a folder is chosen.
public interface IFolderPickerViewModel
{
    IReadOnlyList<FolderPickerNodeViewModel> Roots { get; }

    FolderPickerNodeViewModel? SelectedFolder { get; set; }

    // Whether the dialog can be confirmed as things are.
    bool CanConfirm { get; }
}
