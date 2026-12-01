using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace RestDraft.UI.Tests.Views;

// What a test does in a dialog with a folder tree, and what it sees there.
internal sealed class FolderDialogDriver
{
    private readonly Window _window;

    public FolderDialogDriver(Window window)
    {
        _window = window;
    }

    // The rows on screen, from the top.
    public List<TreeViewItem> Rows()
    {
        Dispatcher.UIThread.RunJobs();
        return _window.GetVisualDescendants().OfType<TreeViewItem>()
            .Where(row => row.IsEffectivelyVisible)
            .OrderBy(row => row.TranslatePoint(default, _window)!.Value.Y)
            .ToList();
    }

    public TreeViewItem Row(string name)
    {
        return Rows().Single(row => NameOf(row) == name);
    }

    // The texts of the row itself, without those of the rows inside it.
    public static IEnumerable<string?> HeaderTexts(TreeViewItem row)
    {
        return row.GetVisualDescendants().OfType<TextBlock>()
            .Where(block => ReferenceEquals(block.DataContext, row.DataContext) && block.IsEffectivelyVisible)
            .Select(block => block.Text);
    }

    public static TextBlock NameBlock(TreeViewItem row)
    {
        return row.GetVisualDescendants().OfType<TextBlock>().First(block => ReferenceEquals(block.DataContext, row.DataContext));
    }

    public static string? NameOf(TreeViewItem row)
    {
        return NameBlock(row).Text;
    }

    public double LeftOfName(string name)
    {
        return NameBlock(Row(name)).TranslatePoint(default, _window)!.Value.X;
    }

    // The name of the row that has the keyboard focus. Null when no row has it.
    public string? FocusedName()
    {
        var focused = _window.FocusManager?.GetFocusedElement() as Visual;
        var row = focused as TreeViewItem ?? focused?.FindAncestorOfType<TreeViewItem>();
        return row is null ? null : NameOf(row);
    }

    public void Click(string name)
    {
        var block = NameBlock(Row(name));
        var point = block.TranslatePoint(new Point(block.Bounds.Width / 2, block.Bounds.Height / 2), _window)!.Value;
        _window.MouseDown(point, MouseButton.Left);
        _window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    public Button Button(string content)
    {
        return _window.GetVisualDescendants().OfType<Button>()
            .Single(button => button is not ToggleButton && button.Content as string == content);
    }

    public void Press(PhysicalKey key)
    {
        _window.KeyPressQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }
}
