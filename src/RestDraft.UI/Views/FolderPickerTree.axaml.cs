using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Views;

public partial class FolderPickerTree : TreeView
{
    public FolderPickerTree()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDownBeforeRows, RoutingStrategies.Tunnel);
    }

    // Enter was pressed in the tree while the dialog can be confirmed.
    public event EventHandler<RoutedEventArgs>? Confirmed;

    // The theme of the tree is found by the control type, so this type uses the theme of TreeView.
    protected override Type StyleKeyOverride => typeof(TreeView);

    // The tree takes Enter for itself, so it would not reach the default button of the dialog. While the dialog cannot
    // be confirmed, the key is left to the tree.
    private void OnKeyDownBeforeRows(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is IFolderPickerViewModel { CanConfirm: true })
        {
            e.Handled = true;
            Confirmed?.Invoke(this, e);
        }
    }
}
