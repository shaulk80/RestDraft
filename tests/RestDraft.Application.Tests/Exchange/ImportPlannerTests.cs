using NUnit.Framework;
using RestDraft.Application.Exchange;
using RestDraft.Domain.Auth;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;

namespace RestDraft.Application.Tests.Exchange;

[TestFixture]
public class ImportPlannerTests
{
    private static readonly string[] ListAndCreate = ["List", "Create"];
    private static readonly string[] CreateOnly = ["Create"];
    private static readonly AuthDefinition FileAuth = new BearerAuth("{{token}}");
    private static readonly AuthDefinition MyAuth = new BasicAuth("ann", "{{password}}");

    private ExchangeFixtures _data = null!;

    [SetUp]
    public void SetUp()
    {
        _data = new ExchangeFixtures();
    }

    [Test]
    public void NewCollectionTakesEverythingTicked()
    {
        var plan = Plan(ImportTarget.NewCollection("  Imported "), overwrite: false, _data.AllTicked, [_data.Target]);

        var created = plan.Collections.Single(collection => collection.Name == "Imported");
        Assert.That(plan.Collections, Has.Count.EqualTo(2));
        Assert.That(created.Root.Folders.Single().Requests.Select(request => request.Name), Is.EqualTo(ListAndCreate));
        Assert.That(created.Root.Requests.Single().Name, Is.EqualTo("Ping"));
        Assert.That(plan.Counts, Is.EqualTo(new ImportCounts(1, 3, 0, 0)));
    }

    [TestCase(false, 0, 1)]
    [TestCase(true, 1, 0)]
    public void ExistingRequestIsSkippedOrOverwrittenByName(bool overwrite, int overwritten, int skipped)
    {
        var plan = Plan(ImportTarget.Existing(_data.Target.Id), overwrite, _data.AllTicked, [_data.Target]);

        var api = plan.Collections.Single().Root.Folders.Single();
        var list = api.Requests.Single(request => request.Name == "list");
        Guid[] expectedOverwritten = overwrite ? [_data.TargetList.Id] : [];
        Assert.That(plan.Counts, Is.EqualTo(new ImportCounts(0, 2, overwritten, skipped)));
        Assert.That(list.Id, Is.EqualTo(_data.TargetList.Id));
        Assert.That(list.Url, Is.EqualTo(overwrite ? "http://file/list" : "http://mine/list"));
        Assert.That(api.Requests.Select(request => request.Name), Does.Contain("Create").And.Contain("Other"));
        Assert.That(plan.OverwrittenRequestIds, Is.EqualTo(expectedOverwritten));
    }

    [Test]
    public void ExistingFolderIsMergedAndNothingIsDeleted()
    {
        var plan = Plan(ImportTarget.Existing(_data.Target.Id), overwrite: true, _data.AllTicked, [_data.Target]);

        var root = plan.Collections.Single().Root;
        Assert.That(root.Folders.Single().Id, Is.EqualTo(_data.TargetApi.Id));
        Assert.That(root.Folders.Single().Requests.Select(request => request.Name), Does.Contain("Other"));
        Assert.That(root.Requests.Single().Name, Is.EqualTo("Ping"));
    }

    [Test]
    public void UntickedItemsAreLeftOutAndATickedRequestBringsItsFolders()
    {
        var ticked = new HashSet<Guid> { _data.SourceCreate.Id };

        var plan = Plan(ImportTarget.NewCollection("New"), overwrite: false, ticked, []);

        var root = plan.Collections.Single().Root;
        Assert.That(root.Requests, Is.Empty);
        Assert.That(root.Folders.Single().Requests.Select(request => request.Name), Is.EqualTo(CreateOnly));
        Assert.That(plan.Counts, Is.EqualTo(new ImportCounts(1, 1, 0, 0)));
    }

    [Test]
    public void NothingTickedChangesNothing()
    {
        var plan = Plan(ImportTarget.Existing(_data.Target.Id), overwrite: true, new HashSet<Guid>(), [_data.Target]);

        Assert.That(plan.Counts.HasChanges, Is.False);
        Assert.That(ExchangeFixtures.Describe(plan.Collections.Single().Root), Is.EqualTo(ExchangeFixtures.Describe(_data.Target.Root)));
    }

    [Test]
    public void NewItemMeetingTheOtherKindOfSameNameGetsANumber()
    {
        var clashing = ExchangeFixtures.Folder(string.Empty, [ExchangeFixtures.Request("api", "http://file/api")]);
        var source = new Collection(Guid.NewGuid(), "File", clashing);

        var plan = ImportPlanner.Plan([_data.Target], source, new ImportOptions(ImportTarget.Existing(_data.Target.Id), new HashSet<Guid> { source.Id })).Value!;

        Assert.That(plan.Collections.Single().Root.Requests.Single().Name, Is.EqualTo("api 2"));
    }

    [Test]
    public void TreeShowsWhichItemsExistInTheTarget()
    {
        var plan = Plan(ImportTarget.Existing(_data.Target.Id), overwrite: false, _data.AllTicked, [_data.Target]);

        var api = plan.Tree.Children.Single(node => node.Kind == PlanNodeKind.Folder);
        Assert.That(api.Status, Is.EqualTo(PlanStatus.Exists));
        Assert.That(api.Children.Single(node => node.Name == "List").Status, Is.EqualTo(PlanStatus.Exists));
        Assert.That(api.Children.Single(node => node.Name == "Create").Status, Is.EqualTo(PlanStatus.New));
        Assert.That(plan.Tree.Children.Single(node => node.Name == "Ping").Status, Is.EqualTo(PlanStatus.New));
    }

    [Test]
    public void TreeOfANewCollectionIsAllNew()
    {
        var plan = Plan(ImportTarget.NewCollection("New"), overwrite: false, _data.AllTicked, [_data.Target]);

        var statuses = plan.Tree.Children.SelectMany(node => new[] { node }.Concat(node.Children)).Select(node => node.Status);
        Assert.That(statuses, Is.All.EqualTo(PlanStatus.New));
    }

    [Test]
    public void MissingTargetCollectionFails()
    {
        var result = ImportPlanner.Plan([_data.Target], _data.Source, new ImportOptions(ImportTarget.Existing(Guid.NewGuid()), _data.AllTicked));

        Assert.That(result.Error?.Category, Is.EqualTo(ErrorCategory.NotFound));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void EmptyNameForANewCollectionFails(string name)
    {
        var result = ImportPlanner.Plan([], _data.Source, new ImportOptions(ImportTarget.NewCollection(name), _data.AllTicked));

        Assert.That(result.Error?.Category, Is.EqualTo(ErrorCategory.Validation));
    }

    [TestCase("root", "Shop")]
    [TestCase("existing", "Shop / API")]
    [TestCase("nested", "Shop / API / Old")]
    [TestCase("new", "Shop / Imported")]
    public void TheContentGoesIntoTheChosenFolder(string choice, string expectedName)
    {
        var old = ExchangeFixtures.Folder("Old", []);
        var target = _data.Target with
        {
            Root = FolderTree.InsertFolder(_data.Target.Root, _data.TargetApi.Id, old, null),
        };

        var plan = PlanInto(target, FolderNamed(choice, _data.TargetApi.Id, old.Id), _data.AllTicked);

        var collection = plan.Collections.Single();
        var taker = choice == "root" ? collection.Root : FolderTree.FindFolder(collection.Root, plan.TargetNodeId)!;
        var expectedNodeId = choice == "root" ? collection.Id : taker.Id;
        Assert.That(plan.TargetName, Is.EqualTo(expectedName));
        Assert.That(plan.TargetNodeId, Is.EqualTo(expectedNodeId));
        Assert.That(taker.Requests.Select(request => request.Name), Does.Contain("Ping"));
        Assert.That(FolderTree.AllRequests(collection.Root).Count(request => request.Name == "Ping"), Is.EqualTo(1));
    }

    [Test]
    public void ItemsAreMatchedInTheChosenFolderOnly()
    {
        var copy = ExchangeFixtures.Request("List", "http://backup/list");
        var backup = ExchangeFixtures.Folder("Backup", [], [ExchangeFixtures.Folder("API", [copy])]);
        var target = _data.Target with { Root = FolderTree.InsertFolder(_data.Target.Root, _data.Target.Root.Id, backup, null) };

        var plan = PlanInto(target, new ExistingImportFolder(backup.Id), _data.AllTicked, overwrite: true);

        var root = plan.Collections.Single().Root;
        Assert.That(plan.Counts, Is.EqualTo(new ImportCounts(0, 2, 1, 0)));
        Assert.That(plan.OverwrittenRequestIds, Is.EqualTo(new[] { copy.Id }));
        Assert.That(FolderTree.FindRequest(root, copy.Id)?.Url, Is.EqualTo("http://file/list"));
        Assert.That(FolderTree.FindRequest(root, _data.TargetList.Id)?.Url, Is.EqualTo("http://mine/list"));
    }

    [Test]
    public void EverythingIsNewInANewFolder()
    {
        var plan = PlanInto(_data.Target, new NewImportFolder("  Imported "), _data.AllTicked, overwrite: true);

        var folder = plan.Collections.Single().Root.Folders.Single(child => child.Name == "Imported");
        var statuses = plan.Tree.Children.SelectMany(node => new[] { node }.Concat(node.Children)).Select(node => node.Status);
        Assert.That(statuses, Is.All.EqualTo(PlanStatus.New));
        Assert.That(plan.Counts, Is.EqualTo(new ImportCounts(1, 3, 0, 0)));
        Assert.That(folder.Folders.Single().Requests.Select(request => request.Name), Is.EqualTo(ListAndCreate));
    }

    [Test]
    public void PlanningANewFolderAgainGivesTheSameId()
    {
        var first = PlanInto(_data.Target, new NewImportFolder("Imported"), _data.AllTicked);

        var second = PlanInto(_data.Target, new NewImportFolder("Imported"), _data.AllTicked);

        Assert.That(second.TargetNodeId, Is.EqualTo(first.TargetNodeId));
    }

    [Test]
    public void ANewFolderIsNotCreatedWhenNothingIsTicked()
    {
        var plan = PlanInto(_data.Target, new NewImportFolder("Imported"), []);

        Assert.That(plan.Counts.HasChanges, Is.False);
        Assert.That(ExchangeFixtures.Describe(plan.Collections.Single().Root), Is.EqualTo(ExchangeFixtures.Describe(_data.Target.Root)));
    }

    [TestCase("", "must not be empty")]
    [TestCase("   ", "must not be empty")]
    [TestCase(" api ", "already exists")]
    public void ANewFolderNeedsAFreeName(string name, string expectedInMessage)
    {
        var options = new ImportOptions(ImportTarget.Existing(_data.Target.Id, new NewImportFolder(name)), _data.AllTicked);

        var result = ImportPlanner.Plan([_data.Target], _data.Source, options);

        Assert.That(result.Error?.Category, Is.EqualTo(ErrorCategory.Validation));
        Assert.That(result.Error?.Message, Does.Contain(expectedInMessage));
    }

    // The root is not one of the folders to choose: it has its own choice.
    [TestCase(false)]
    [TestCase(true)]
    public void AMissingTargetFolderFails(bool isTheRoot)
    {
        var folderId = isTheRoot ? _data.Target.Root.Id : Guid.NewGuid();
        var options = new ImportOptions(ImportTarget.Existing(_data.Target.Id, new ExistingImportFolder(folderId)), _data.AllTicked);

        var result = ImportPlanner.Plan([_data.Target], _data.Source, options);

        Assert.That(result.Error?.Category, Is.EqualTo(ErrorCategory.NotFound));
    }

    // Create is new in the target, and List is there already.
    [TestCase(true, false, "file", "mine")]
    [TestCase(true, true, "file", "file")]
    [TestCase(false, false, "none", "mine")]
    [TestCase(false, true, "none", "mine")]
    public void AuthenticationIsAddedOnlyWhenChosenAndIsNeverTakenFromAnExistingRequest(
        bool includeAuthentication,
        bool overwrite,
        string expectedOfNew,
        string expectedOfExisting)
    {
        var source = WithAuth(_data.Source, FileAuth);
        var options = new ImportOptions(ImportTarget.Existing(_data.Target.Id), _data.AllTicked, overwrite, includeAuthentication);

        var plan = ImportPlanner.Plan([WithAuth(_data.Target, MyAuth)], source, options).Value!;

        var api = plan.Collections.Single().Root.Folders.Single();
        Assert.That(api.Requests.Single(request => request.Name == "Create").Auth, Is.EqualTo(AuthNamed(expectedOfNew)));
        Assert.That(api.Requests.Single(request => request.Name == "list").Auth, Is.EqualTo(AuthNamed(expectedOfExisting)));
    }

    [Test]
    public void ANewCollectionWithoutAuthenticationHasNoneAtAnyDepth()
    {
        var options = new ImportOptions(ImportTarget.NewCollection("New"), _data.AllTicked, IncludeAuthentication: false);

        var plan = ImportPlanner.Plan([], WithAuth(_data.Source, FileAuth), options).Value!;

        var requests = FolderTree.AllRequests(plan.Collections.Single().Root).ToList();
        Assert.That(requests, Has.Count.EqualTo(3));
        Assert.That(requests.Select(request => request.Auth), Is.All.InstanceOf<NoAuth>());
    }

    // Test cases carry names because attribute arguments must be constants.
    private static ImportFolder FolderNamed(string choice, Guid apiId, Guid nestedId)
    {
        return choice switch
        {
            "existing" => new ExistingImportFolder(apiId),
            "nested" => new ExistingImportFolder(nestedId),
            "new" => new NewImportFolder("Imported"),
            _ => new RootImportFolder(),
        };
    }

    private static Collection WithAuth(Collection collection, AuthDefinition auth)
    {
        return collection with { Root = FolderTree.MapRequests(collection.Root, request => request with { Auth = auth }) };
    }

    // Test cases carry names because attribute arguments must be constants.
    private static AuthDefinition AuthNamed(string name)
    {
        return name switch
        {
            "file" => FileAuth,
            "mine" => MyAuth,
            _ => new NoAuth(),
        };
    }

    private ImportPlan PlanInto(Collection target, ImportFolder folder, HashSet<Guid> ticked, bool overwrite = false)
    {
        return Plan(ImportTarget.Existing(target.Id, folder), overwrite, ticked, [target]);
    }

    private ImportPlan Plan(ImportTarget target, bool overwrite, HashSet<Guid> ticked, IReadOnlyList<Collection> existing)
    {
        return ImportPlanner.Plan(existing, _data.Source, new ImportOptions(target, ticked, overwrite)).Value!;
    }
}
