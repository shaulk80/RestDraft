using RestDraft.Domain.Collections;
using RestDraft.UI.Services;

namespace RestDraft.UI.ViewModels;

public sealed class SaveDestinationViewModel : ViewModelBase, IFolderPickerViewModel
{
    private string _name;
    private FolderPickerNodeViewModel? _selectedFolder;

    // The dialog starts at the first collection.
    public SaveDestinationViewModel(string suggestedName, IReadOnlyList<Collection> collections)
    {
        _name = suggestedName;
        Roots = FolderPickerNodes.From(collections);
        _selectedFolder = Roots.Count > 0 ? Roots[0] : null;
    }

    // The collections and their folders, without requests.
    public IReadOnlyList<FolderPickerNodeViewModel> Roots { get; }

    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value))
            {
                RaisePropertyChanged(nameof(CanSave));
                RaisePropertyChanged(nameof(NameWarning));
            }
        }
    }

    public FolderPickerNodeViewModel? SelectedFolder
    {
        get => _selectedFolder;
        set
        {
            if (SetProperty(ref _selectedFolder, value))
            {
                RaisePropertyChanged(nameof(CanSave));
                RaisePropertyChanged(nameof(NameWarning));
            }
        }
    }

    public bool CanSave => SelectedFolder is not null && !string.IsNullOrWhiteSpace(Name);

    // The save still goes ahead when the name is taken, under the next free name. The warning says which.
    public string NameWarning
    {
        get
        {
            if (!CanSave || SelectedFolder is not { } choice)
            {
                return string.Empty;
            }

            var name = Name.Trim();
            if (ChildNameRules.ValidateChildName(name, choice.Folder, null).IsSuccess)
            {
                return string.Empty;
            }

            return $"'{name}' is already used in this folder. The request will be saved as '{ChildNameRules.NextAvailableName(name, choice.Folder)}'.";
        }
    }

    public SaveDestination? Destination
    {
        get
        {
            if (!CanSave || SelectedFolder is not { } folder)
            {
                return null;
            }

            return new SaveDestination(folder.Folder.Id, folder.ExpandId, Name.Trim());
        }
    }

    bool IFolderPickerViewModel.CanConfirm => CanSave;
}
