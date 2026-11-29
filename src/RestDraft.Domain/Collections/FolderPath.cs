namespace RestDraft.Domain.Collections;

// A folder with the names that lead to it, such as "Users / Admins".
public sealed record FolderPath(Folder Folder, string Path);
