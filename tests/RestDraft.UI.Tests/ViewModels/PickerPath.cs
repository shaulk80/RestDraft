using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// A folder of a dialog's folder tree, and its path such as "Shop/Users/Admins".
internal sealed record PickerPath(FolderPickerNodeViewModel Node, string Path);
