using RestDraft.Domain.Collections;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// Collection "C": the folder F1 and the requests R1 and R2. Collection "D": the folder G, which holds the folder H.
// ShowAsMoved makes the stored collections what they are after R1 and R2 have moved into H.
internal sealed class MoveToTree
{
    private readonly IReadOnlyList<Collection> _afterTheMove;

    private MoveToTree(TreeFixtures fixtures, CollectionsTreeViewModel sidebar, Guid targetId, IReadOnlyList<Collection> afterTheMove)
    {
        Fixtures = fixtures;
        Sidebar = sidebar;
        TargetId = targetId;
        _afterTheMove = afterTheMove;
    }

    public TreeFixtures Fixtures { get; }

    public CollectionsTreeViewModel Sidebar { get; }

    // The folder H.
    public Guid TargetId { get; }

    public static async Task<MoveToTree> CreateAsync()
    {
        var requests = new[] { Request("R1"), Request("R2") };
        var f1 = TreeFixtures.CreateFolder("F1");
        var h = TreeFixtures.CreateFolder("H");
        var g = TreeFixtures.CreateFolder("G", [h]);
        var source = new Collection(Guid.NewGuid(), "C", new Folder(Guid.NewGuid(), string.Empty, [f1], requests));
        var target = new Collection(Guid.NewGuid(), "D", TreeFixtures.CreateFolder(string.Empty, [g]));
        var filled = g with { Folders = [h with { Requests = requests }] };
        IReadOnlyList<Collection> afterTheMove =
        [
            source with { Root = source.Root with { Requests = [] } },
            target with { Root = target.Root with { Folders = [filled] } },
        ];

        var fixtures = new TreeFixtures();
        fixtures.SetCollections([source, target]);
        var sidebar = fixtures.CreateSidebar();
        await sidebar.ReloadAsync();
        return new MoveToTree(fixtures, sidebar, h.Id, afterTheMove);
    }

    public void ShowAsMoved()
    {
        Fixtures.SetCollections(_afterTheMove);
    }

    public TreeNodeViewModel Node(string name)
    {
        return Flatten(Sidebar.Roots).First(node => node.Name == name);
    }

    // The nodes with these names, written as "R1,R2".
    public List<TreeNodeViewModel> Nodes(string names)
    {
        return names.Split(',').Select(Node).ToList();
    }

    public Guid Id(string name)
    {
        return Node(name).Id;
    }

    private static RequestDefinition Request(string name)
    {
        return new RequestDefinition { Id = Guid.NewGuid(), Name = name };
    }

    private static IEnumerable<TreeNodeViewModel> Flatten(IEnumerable<TreeNodeViewModel> nodes)
    {
        return nodes.SelectMany(node => new[] { node }.Concat(Flatten(node.Children)));
    }
}
