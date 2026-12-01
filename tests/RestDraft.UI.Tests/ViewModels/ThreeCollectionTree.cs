using FakeItEasy;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// Collection "A": the folder F1, which holds the request R1, and the request R2. Collection "B": the folder G, which holds
// the folder H with the request R5, and the request R3. Collection "C": the request R4.
internal sealed class ThreeCollectionTree
{
    private readonly Dictionary<string, Guid> _ids;

    private ThreeCollectionTree()
    {
        var f1 = new Folder(Guid.NewGuid(), "F1", [], [Request("R1")]);
        var h = new Folder(Guid.NewGuid(), "H", [], [Request("R5")]);
        var g = TreeFixtures.CreateFolder("G", [h]);
        First = new Collection(Guid.NewGuid(), "A", new Folder(Guid.NewGuid(), string.Empty, [f1], [Request("R2")]));
        Second = new Collection(Guid.NewGuid(), "B", new Folder(Guid.NewGuid(), string.Empty, [g], [Request("R3")]));
        Third = new Collection(Guid.NewGuid(), "C", new Folder(Guid.NewGuid(), string.Empty, [], [Request("R4")]));
        _ids = IdsByName([First, Second, Third]);
        Fixtures = new TreeFixtures();
        Store(First, Second, Third);
        Sidebar = Fixtures.CreateSidebar();
    }

    public TreeFixtures Fixtures { get; }

    public CollectionsTreeViewModel Sidebar { get; }

    public Collection First { get; }

    public Collection Second { get; }

    public Collection Third { get; }

    // The names of the top-level rows, as in "F1,R2".
    public string RootNames => string.Join(",", Sidebar.Roots.Select(node => node.Name));

    public string ChoiceNames => string.Join(",", Sidebar.Picker.Choices.Select(choice => choice.Name));

    public string? ShownName => Sidebar.Picker.SelectedChoice?.Name;

    public string SelectedNames => string.Join(",", Sidebar.Selection.InTreeOrder().Select(node => node.Name));

    // A tree whose collections have not been read yet.
    public static ThreeCollectionTree Create()
    {
        return new ThreeCollectionTree();
    }

    // The remembered collection is named, as in "B".
    public static async Task<ThreeCollectionTree> CreateAsync(bool showsOneCollection, string? remembered = null)
    {
        var tree = Create();
        tree.Sidebar.SetDisplay(showsOneCollection, remembered is null ? null : tree.Id(remembered));
        await tree.Sidebar.ReloadAsync();
        return tree;
    }

    // What the next reading of the collections gives.
    public void Store(params Collection[] collections)
    {
        Fixtures.SetCollections(collections);
    }

    // The id of the collection, folder or request with the name, whether or not it has a row.
    public Guid Id(string name)
    {
        return _ids[name];
    }

    // A node that has a row.
    public TreeNodeViewModel Node(string name)
    {
        return Sidebar.Roots.SelectMany(root => root.SelfAndDescendants()).First(node => node.Name == name);
    }

    // As the user does in the list above the tree.
    public void Choose(string name)
    {
        Sidebar.Picker.SelectedChoice = Sidebar.Picker.Choices.Single(choice => choice.Name == name);
    }

    // Deleting the collection takes it out of what the next reading gives.
    public void AcceptDeleteOf(Guid collectionId, params Collection[] left)
    {
        A.CallTo(() => Fixtures.Collections.DeleteAsync(collectionId, A<CancellationToken>._))
            .Invokes(() => Store(left))
            .Returns(Task.FromResult(Result.Success()));
    }

    private static Dictionary<string, Guid> IdsByName(IReadOnlyList<Collection> collections)
    {
        var ids = collections.ToDictionary(collection => collection.Name, collection => collection.Id);
        foreach (var folder in collections.SelectMany(collection => FolderTree.PathsBelow(collection.Root)).Select(path => path.Folder))
        {
            ids.Add(folder.Name, folder.Id);
        }

        foreach (var request in collections.SelectMany(collection => FolderTree.AllRequests(collection.Root)))
        {
            ids.Add(request.Name, request.Id);
        }

        return ids;
    }

    private static RequestDefinition Request(string name)
    {
        return new RequestDefinition { Id = Guid.NewGuid(), Name = name };
    }
}
