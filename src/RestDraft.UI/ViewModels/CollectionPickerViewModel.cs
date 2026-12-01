using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;

namespace RestDraft.UI.ViewModels;

// The list above the tree for showing one collection at a time: the collections to choose from, the chosen one, and its
// node. That node has no row in the tree, so the header renames it and opens its menu.
public sealed class CollectionPickerViewModel : ViewModelBase
{
    private readonly Action<Guid> _chosenByUser;
    private IReadOnlyList<CollectionChoice> _choices = [];
    private CollectionChoice? _selectedChoice;
    private CollectionNodeViewModel? _collection;
    private bool _isShown;
    private bool _isRestored;
    private bool _isShowing;

    public CollectionPickerViewModel(Action<Guid> chosenByUser)
    {
        _chosenByUser = chosenByUser;
    }

    // Whether the tree shows one collection at a time, so the picker is on screen.
    public bool IsShown
    {
        get => _isShown;
        private set => SetProperty(ref _isShown, value);
    }

    // The chosen collection. While the whole tree is shown it is the one to return to.
    public Guid? CollectionId { get; private set; }

    public IReadOnlyList<CollectionChoice> Choices
    {
        get => _choices;
        private set
        {
            if (SetProperty(ref _choices, value))
            {
                RaisePropertyChanged(nameof(HasChoices));
            }
        }
    }

    public bool HasChoices => Choices.Count > 0;

    // Bound to the combo box. What the box writes while it is given new items is not a choice of the user, and neither
    // is nothing.
    public CollectionChoice? SelectedChoice
    {
        get => _selectedChoice;
        set
        {
            if (!_isShowing && value is not null && value.Id != CollectionId)
            {
                _chosenByUser(value.Id);
            }
        }
    }

    // The node of the chosen collection. Null while the whole tree is shown, or when there is no collection.
    public CollectionNodeViewModel? Collection
    {
        get => _collection;
        private set => SetProperty(ref _collection, value);
    }

    // The collection chosen when the app was last closed. It counts on the first call only: after that the picker knows
    // what it shows.
    public void Restore(Guid? collectionId)
    {
        if (!_isRestored)
        {
            _isRestored = true;
            CollectionId = collectionId;
        }
    }

    // Starts to show one collection: the preferred one, or the one chosen before, or else the first.
    public void TurnOn(IReadOnlyList<Collection> collections, Guid? preferredId)
    {
        IsShown = true;
        CollectionId = preferredId ?? CollectionId;
        // Before the collections have been read, the remembered one waits for them.
        if (collections.Count > 0)
        {
            Follow(collections, collections, null);
        }
    }

    public void TurnOff()
    {
        IsShown = false;
    }

    public void Choose(Guid collectionId)
    {
        CollectionId = collectionId;
    }

    // Moves the choice along with a new reading of the collections: to the one that holds the node, if one is given and
    // found. Else the choice stays. A collection that is gone gives way to the one that took its place in the list, or to
    // the one before it.
    public void Follow(IReadOnlyList<Collection> previous, IReadOnlyList<Collection> current, Guid? nodeId)
    {
        if (!IsShown)
        {
            return;
        }

        var holder = nodeId is { } id ? CollectionSet.FindByNode(current, id) : null;
        CollectionId = holder?.Id ?? SameOrSuccessor(previous, current);
    }

    // Takes what the tree was just built from. The collection is the node of the chosen one, if the picker is shown.
    public void Show(IReadOnlyList<Collection> collections, CollectionNodeViewModel? collection)
    {
        var choices = collections.Select(item => new CollectionChoice(item.Id, item.Name)).ToList();
        _isShowing = true;
        // New items only when they differ, so the combo box is left alone otherwise. It is told to select nothing first:
        // else it drops the choice while it takes the items, and the binding sees no reason to give it again.
        if (!choices.SequenceEqual(Choices))
        {
            Select(null);
            Choices = choices;
        }

        Collection = collection;
        Select(Choices.FirstOrDefault(choice => choice.Id == CollectionId));
        _isShowing = false;
    }

    private void Select(CollectionChoice? choice)
    {
        SetProperty(ref _selectedChoice, choice, nameof(SelectedChoice));
    }

    private Guid? SameOrSuccessor(IReadOnlyList<Collection> previous, IReadOnlyList<Collection> current)
    {
        if (current.Count == 0)
        {
            return null;
        }

        if (current.Any(item => item.Id == CollectionId))
        {
            return CollectionId;
        }

        // -1, for a choice that was in neither list, gives the first.
        var place = previous.Select(item => (Guid?)item.Id).ToList().IndexOf(CollectionId);
        return current[Math.Clamp(place, 0, current.Count - 1)].Id;
    }
}
