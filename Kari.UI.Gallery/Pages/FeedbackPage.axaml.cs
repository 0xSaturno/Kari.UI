using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Interactivity;
using Kari.UI.Controls;

namespace Kari.UI.Gallery.Pages;

public partial class FeedbackPage : UserControl
{
    private WindowNotificationManager? _notifications;

    private WindowNotificationManager Notifications
    {
        get
        {
            if (_notifications != null) return _notifications;
            _notifications = new WindowNotificationManager(Owner) { Position = (NotificationPosition)Positions.SelectedItem! };
            _notifications.ApplyTemplate(); // Avalonia 12 loses a notification that is shown before this
            return _notifications;
        }
    }

    public FeedbackPage()
    {
        InitializeComponent();
        Positions.ItemsSource = ToastPositions.ItemsSource = Enum.GetValues<NotificationPosition>();
        ToastPositions.SelectedItem = NotificationPosition.BottomCenter;
        Positions.SelectedItem = NotificationPosition.TopRight;
        RefreshItems.ItemsSource = Enumerable.Range(1, 12).Select(i => $"Item {i}");
    }

    private Window Owner => (Window)TopLevel.GetTopLevel(this)!;

    private void OnToastClick(object? sender, RoutedEventArgs e)
    {
        var kind = (KariToastKind)((Button)e.Source!).Tag!;
        App.Toasts.Show(kind.ToString().ToUpperInvariant(), $"{kind} toast message", kind);
    }

    private void OnToastPositionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window) window.ToastHost.Position = (NotificationPosition)ToastPositions.SelectedItem!;
    }

    private void OnNotificationClick(object? sender, RoutedEventArgs e)
    {
        var type = (NotificationType)((Button)e.Source!).Tag!;
        Notifications.Show(type switch
        {
            NotificationType.Success => new Notification("Export finished", "12 files saved to the output folder.", type),
            NotificationType.Warning => new Notification("Missing texture", "2 slots use a placeholder image.", type),
            NotificationType.Error => new Notification("Export failed", "The output folder is read only.", type),
            _ => new Notification("Update available", "Version 1.4 is ready to install.", type)
        });
    }

    private void OnActionNotificationClick(object? sender, RoutedEventArgs e) =>
        Notifications.Show(new KariNotification("Layer deleted", "Background_02", "Undo",
            () => App.Toasts.Show("UNDO", "Layer restored", KariToastKind.Undo)));

    private void OnPositionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_notifications != null) _notifications.Position = (NotificationPosition)Positions.SelectedItem!;
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e) => Refresher.RequestRefresh();

    private async void OnRefreshRequested(object? sender, RefreshRequestedEventArgs e)
    {
        var deferral = e.GetDeferral();
        await Task.Delay(2500);
        deferral.Complete();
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
