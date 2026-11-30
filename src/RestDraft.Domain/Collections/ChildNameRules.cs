using RestDraft.Domain.Results;

namespace RestDraft.Domain.Collections;

public static class ChildNameRules
{
    private const string NewFolderBaseName = "New folder";

    public static Result ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure(ResultErrors.Validation("Name must not be empty."));
        }

        return Result.Success();
    }

    public static Result ValidateChildName(string name, Folder parent, Guid? renamingId)
    {
        var nameResult = ValidateName(name);
        if (!nameResult.IsSuccess)
        {
            return nameResult;
        }

        var trimmed = name.Trim();
        if (IsTaken(trimmed, ChildNames(parent, renamingId).ToList()))
        {
            return NamesTaken([trimmed]);
        }

        return Result.Success();
    }

    // Whether folders and requests with these names can all be added to the folder. The error names those that cannot.
    public static Result ValidateNewChildren(IReadOnlyList<string> names, Folder parent)
    {
        var clashes = ClashingNames(names, parent);
        return clashes.Count == 0 ? Result.Success() : NamesTaken(clashes);
    }

    // The names among these that the folder already uses for one of its folders or requests.
    public static IReadOnlyList<string> ClashingNames(IReadOnlyList<string> names, Folder parent)
    {
        var taken = ChildNames(parent, null).ToList();
        return names.Where(name => IsTaken(name, taken)).ToList();
    }

    public static string NextAvailableName(string baseName, Folder parent)
    {
        return NextAvailableName(baseName, ChildNames(parent, null).ToList());
    }

    // The name as it is when no other name taken is the same, else with the lowest number from 2 that is free.
    public static string NextAvailableName(string baseName, IReadOnlyCollection<string> takenNames)
    {
        var candidate = baseName;
        for (var suffix = 2; IsTaken(candidate, takenNames); suffix++)
        {
            candidate = $"{baseName} {suffix}";
        }

        return candidate;
    }

    public static bool IsSameName(string first, string second)
    {
        return string.Equals(first.Trim(), second.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public static string NewFolderName(Folder parent)
    {
        return NextAvailableName(NewFolderBaseName, parent);
    }

    private static Result NamesTaken(IReadOnlyList<string> names)
    {
        var message = names.Count == 1
            ? $"A folder or request named {NameList.Describe(names)} already exists here."
            : $"Folders or requests named {NameList.Describe(names)} already exist here.";
        return Result.Failure(ResultErrors.Validation(message));
    }

    private static bool IsTaken(string name, IReadOnlyCollection<string> takenNames)
    {
        return takenNames.Any(taken => IsSameName(taken, name));
    }

    private static IEnumerable<string> ChildNames(Folder parent, Guid? renamingId)
    {
        return parent.Folders
            .Where(folder => folder.Id != renamingId)
            .Select(folder => folder.Name)
            .Concat(parent.Requests
                .Where(request => request.Id != renamingId)
                .Select(request => request.Name));
    }
}
