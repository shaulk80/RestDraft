using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;
using RestDraft.UI.Behaviors;
using RestDraft.UI.Services;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

[TestFixture]
public class DialogAccessibilityTests
{
    private Window? _window;

    [TearDown]
    public void TearDown()
    {
        _window?.Close();
    }

    [AvaloniaTest]
    public void CheckerReportsControlsWithoutAName()
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBox { PlaceholderText = "Unnamed" });
        panel.Children.Add(new TextBox { PlaceholderText = "Named" });
        AutomationProperties.SetName(panel.Children[1], "Named box");
        panel.Children.Add(new Button { Content = "Send" });
        panel.Children.Add(new Button());
        Show(new Window { Content = panel });

        var unnamed = AccessibleNameChecker.FindUnnamed(_window!);

        Assert.That(unnamed, Has.Count.EqualTo(2));
    }

    [AvaloniaTest]
    public void SettingsDialogControlsAreNamed()
    {
        Show(new SettingsWindow());

        Assert.That(AccessibleNameChecker.FindUnnamed(_window!), Is.Empty);
    }

    [AvaloniaTest]
    public void AboutDialogControlsAreNamed()
    {
        Show(new AboutWindow());

        Assert.That(AccessibleNameChecker.FindUnnamed(_window!), Is.Empty);
    }

    [AvaloniaTest]
    public void SaveDestinationDialogControlsAreNamed()
    {
        Show(new SaveDestinationWindow());

        Assert.That(AccessibleNameChecker.FindUnnamed(_window!), Is.Empty);
    }

    [AvaloniaTest]
    public void MoveDestinationDialogControlsAreNamed()
    {
        Show(new MoveDestinationWindow());

        Assert.That(AccessibleNameChecker.FindUnnamed(_window!), Is.Empty);
    }

    [AvaloniaTest]
    public void UnlockDialogControlsAreNamed()
    {
        Show(new UnlockDialogWindow());

        Assert.That(AccessibleNameChecker.FindUnnamed(_window!), Is.Empty);
    }

    [AvaloniaTest]
    public void MasterPasswordDialogControlsAreNamed()
    {
        Show(new MasterPasswordSetupWindow());

        Assert.That(AccessibleNameChecker.FindUnnamed(_window!), Is.Empty);
    }

    [AvaloniaTest]
    public void EnvironmentEditorControlsAreNamed()
    {
        Show(new EnvironmentEditorWindow());

        Assert.That(AccessibleNameChecker.FindUnnamed(_window!), Is.Empty);
    }

    [AvaloniaTest]
    public void ConfirmationDialogControlsAreNamed()
    {
        Show(new ConfirmationWindow { DataContext = new ConfirmationViewModel(ConfirmationRequest.Import("Import anyway?")) });

        Assert.That(AccessibleNameChecker.FindUnnamed(_window!), Is.Empty);
    }

    [AvaloniaTest]
    public void SaveChangesDialogControlsAreNamed()
    {
        Show(new SaveChangesWindow());

        Assert.That(AccessibleNameChecker.FindUnnamed(_window!), Is.Empty);
    }

    [TestCase(typeof(ConfirmationWindow))]
    [TestCase(typeof(ExportSelectionWindow))]
    [TestCase(typeof(ImportPreviewWindow))]
    [TestCase(typeof(ImportUrlWindow))]
    [TestCase(typeof(MoveDestinationWindow))]
    [TestCase(typeof(SaveChangesWindow))]
    [TestCase(typeof(SaveDestinationWindow))]
    [TestCase(typeof(UnlockDialogWindow))]
    [TestCase(typeof(MasterPasswordSetupWindow))]
    [TestCase(typeof(SettingsWindow))]
    [AvaloniaTest]
    public void CancelIsTheRightmostButton(Type windowType)
    {
        Show((Window)Activator.CreateInstance(windowType)!);

        var buttons = _window!.GetVisualDescendants().OfType<Button>().ToList();
        var cancel = buttons.Single(button => button.IsCancel);
        var siblings = buttons.Where(button => button.Parent == cancel.Parent && button != cancel).ToList();

        Assert.That(siblings, Is.Not.Empty);
        Assert.That(siblings.Select(button => button.Bounds.X), Is.All.LessThan(cancel.Bounds.X));
    }

    [AvaloniaTest]
    public void InitialFocusTargetTakesFocusWhenTheWindowOpens()
    {
        var first = new TextBox();
        var target = new TextBox();
        InitialFocus.SetIsTarget(target, true);
        var panel = new StackPanel();
        panel.Children.Add(first);
        panel.Children.Add(target);

        Show(new Window { Content = panel });

        Assert.That(target.IsFocused, Is.True);
        Assert.That(first.IsFocused, Is.False);
    }

    // Only the main window has a taskbar button.
    [TestCase(typeof(AboutWindow))]
    [TestCase(typeof(ConfirmationWindow))]
    [TestCase(typeof(EnvironmentEditorWindow))]
    [TestCase(typeof(ExportSelectionWindow))]
    [TestCase(typeof(ImportPreviewWindow))]
    [TestCase(typeof(ImportUrlWindow))]
    [TestCase(typeof(MasterPasswordSetupWindow))]
    [TestCase(typeof(MoveDestinationWindow))]
    [TestCase(typeof(SaveChangesWindow))]
    [TestCase(typeof(SaveDestinationWindow))]
    [TestCase(typeof(SettingsWindow))]
    [TestCase(typeof(UnlockDialogWindow))]
    [AvaloniaTest]
    public void DialogsAreNotShownInTheTaskbar(Type windowType)
    {
        Show((Window)Activator.CreateInstance(windowType)!);

        Assert.That(_window!.ShowInTaskbar, Is.False);
    }

    [AvaloniaTest]
    public void SettingsDialogOpensWithTheTimeoutBoxFocused()
    {
        Show(new SettingsWindow());

        Assert.That(_window!.FocusManager?.GetFocusedElement(), Is.TypeOf<TextBox>());
    }

    private void Show(Window window)
    {
        _window = window;
        window.Show();
        Dispatcher.UIThread.RunJobs();
    }
}
