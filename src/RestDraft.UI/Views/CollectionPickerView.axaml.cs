using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace RestDraft.UI.Views;

public partial class CollectionPickerView : UserControl
{
    public CollectionPickerView()
    {
        InitializeComponent();
        // The key bindings of the box have handled Enter and Escape by the time this runs.
        NameBox.AddHandler(KeyDownEvent, OnNameKeyDown, handledEventsToo: true);
    }

    // A rename that the keyboard ends leaves the focus on the list, so the keyboard can go on from there. Posted, because
    // the list is hidden until the rename is over.
    private void OnNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            Dispatcher.UIThread.Post(() => Collections.Focus(NavigationMethod.Tab), DispatcherPriority.Background);
        }
    }
}
