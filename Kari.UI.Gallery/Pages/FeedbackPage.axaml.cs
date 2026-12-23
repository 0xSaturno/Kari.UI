using Avalonia.Controls;
using Avalonia.Interactivity;
using Kari.UI.Controls;

namespace Kari.UI.Gallery.Pages;

public partial class FeedbackPage : UserControl
{
    public FeedbackPage() => InitializeComponent();

    private Window Owner => (Window)TopLevel.GetTopLevel(this)!;

    private void OnToastClick(object? sender, RoutedEventArgs e)
    {
        var kind = (KariToastKind)((Button)e.Source!).Tag!;
        App.Toasts.Show(kind.ToString().ToUpperInvariant(), $"{kind} toast message", kind);
    }

    private async void OnConfirmClick(object? sender, RoutedEventArgs e) =>
        ShowResult(await KariDialog.ShowAsync(Owner, "Confirm", "Export project?", "Writes the project to the output folder.",
            "KariIcon.Export", primaryText: "Export"));

    private async void OnDestructiveClick(object? sender, RoutedEventArgs e) =>
        ShowResult(await KariDialog.ShowAsync(Owner, "Unsaved changes", "Save before closing?", "Your changes are lost if you discard them.",
            "KariIcon.Warning", primaryText: "Save", destructiveText: "Discard"));

    private async void OnBodyClick(object? sender, RoutedEventArgs e) =>
        ShowResult(await KariDialog.ShowAsync(Owner, "Rename", "Rename layer", "Enter the new name.",
            "KariIcon.Layers", primaryText: "Rename", bodyContent: new TextBox { Text = "Layer 1" }));

    private static void ShowResult(KariDialogResult result) => App.Toasts.Show("DIALOG", $"Result: {result}");
}
