using System;
using Avalonia.Controls.Notifications;

namespace Kari.UI.Controls;

/// <summary>
/// A <see cref="Notification"/> with a button. Show it with Avalonia's WindowNotificationManager. The button runs the action and closes
/// the card. It stays for 10 seconds instead of 5, so there is time to reach the button; TimeSpan.Zero keeps it open.
/// </summary>
public class KariNotification(string? title, string? message, string actionText, Action action,
    NotificationType type = NotificationType.Information, TimeSpan? expiration = null)
    : Notification(title, message, type, expiration ?? TimeSpan.FromSeconds(10))
{
    public string ActionText { get; } = actionText;

    public void RunAction() => action();
}
