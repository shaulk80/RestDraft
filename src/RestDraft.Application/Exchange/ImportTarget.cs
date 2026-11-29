namespace RestDraft.Application.Exchange;

// Where an import goes: a collection that is created with this name, or a folder of one that exists.
public sealed record ImportTarget
{
    private ImportTarget()
    {
    }

    public string NewCollectionName { get; private init; } = string.Empty;

    public Guid? ExistingCollectionId { get; private init; }

    // Matters only for an existing collection.
    public ImportFolder Folder { get; private init; } = new RootImportFolder();

    public bool IsNewCollection => ExistingCollectionId is null;

    public static ImportTarget NewCollection(string name)
    {
        return new ImportTarget { NewCollectionName = name };
    }

    // Without a folder the import goes into the root of the collection.
    public static ImportTarget Existing(Guid collectionId, ImportFolder? folder = null)
    {
        return new ImportTarget { ExistingCollectionId = collectionId, Folder = folder ?? new RootImportFolder() };
    }
}
