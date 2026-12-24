using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;

namespace Kari.UI.Controls;

public enum KariToastKind
{
    Info,
    Undo,
    Redo,
    Success,
    Warning
}

public interface IKariToastService
{
    event Action<string, string, KariToastKind, int>? ToastRequested;
    event Action? DismissRequested;

    void Show(string badge, string message, KariToastKind kind = KariToastKind.Info, int durationMs = 2200);
    void Dismiss();
}

/// <summary>
/// Lightweight, ViewModel-friendly toast service that drives a <see cref="KariToastHost"/>.
/// </summary>
public sealed class KariToastService : IKariToastService
{
    public event Action<string, string, KariToastKind, int>? ToastRequested;
    public event Action? DismissRequested;

    public void Show(string badge, string message, KariToastKind kind = KariToastKind.Info, int durationMs = 2200)
        => ToastRequested?.Invoke(badge, message, kind, durationMs);

    public void Dismiss() => DismissRequested?.Invoke();
}

/// <summary>
/// Self-contained floating studio toast HUD control.
/// Bind <see cref="Service"/> to a <see cref="KariToastService"/> or call <see cref="Show"/> directly.
/// </summary>
[PseudoClasses(":info", ":undo", ":redo", ":success", ":warning", ":open")]
public class KariToastHost : TemplatedControl
{
    public static readonly StyledProperty<IKariToastService?> ServiceProperty =
        AvaloniaProperty.Register<KariToastHost, IKariToastService?>(nameof(Service));

    public static readonly StyledProperty<NotificationPosition> PositionProperty =
        AvaloniaProperty.Register<KariToastHost, NotificationPosition>(nameof(Position), NotificationPosition.BottomCenter);

    public static readonly DirectProperty<KariToastHost, string> BadgeTextProperty =
        AvaloniaProperty.RegisterDirect<KariToastHost, string>(nameof(BadgeText), o => o.BadgeText);

    public static readonly DirectProperty<KariToastHost, string> MessageProperty =
        AvaloniaProperty.RegisterDirect<KariToastHost, string>(nameof(Message), o => o.Message);

    public static readonly DirectProperty<KariToastHost, KariToastKind> KindProperty =
        AvaloniaProperty.RegisterDirect<KariToastHost, KariToastKind>(nameof(Kind), o => o.Kind);

    public static readonly DirectProperty<KariToastHost, bool> IsToastOpenProperty =
        AvaloniaProperty.RegisterDirect<KariToastHost, bool>(nameof(IsToastOpen), o => o.IsToastOpen);

    public static readonly DirectProperty<KariToastHost, double> ToastOpacityProperty =
        AvaloniaProperty.RegisterDirect<KariToastHost, double>(nameof(ToastOpacity), o => o.ToastOpacity);

    private string _badgeText = string.Empty;
    private string _message = string.Empty;
    private KariToastKind _kind = KariToastKind.Info;
    private bool _isToastOpen;
    private double _toastOpacity;
    private CancellationTokenSource? _dismissCts;

    public IKariToastService? Service
    {
        get => GetValue(ServiceProperty);
        set => SetValue(ServiceProperty, value);
    }

    /// <summary>Where the toast appears in its parent: one of the six places notifications can use, bottom center by default.</summary>
    public NotificationPosition Position
    {
        get => GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    public string BadgeText
    {
        get => _badgeText;
        private set => SetAndRaise(BadgeTextProperty, ref _badgeText, value);
    }

    public string Message
    {
        get => _message;
        private set => SetAndRaise(MessageProperty, ref _message, value);
    }

    public KariToastKind Kind
    {
        get => _kind;
        private set
        {
            if (SetAndRaise(KindProperty, ref _kind, value))
                UpdateKindPseudoClasses();
        }
    }

    public bool IsToastOpen
    {
        get => _isToastOpen;
        private set
        {
            if (SetAndRaise(IsToastOpenProperty, ref _isToastOpen, value))
                PseudoClasses.Set(":open", value);
        }
    }

    public double ToastOpacity
    {
        get => _toastOpacity;
        private set => SetAndRaise(ToastOpacityProperty, ref _toastOpacity, value);
    }

    public KariToastHost()
    {
        IsHitTestVisible = false;
        UpdateKindPseudoClasses();
    }

    // shortcut: a screen reader can read an open toast but does not announce it, Avalonia 11.2 has no live regions; set LiveSetting here once it does
    protected override AutomationPeer OnCreateAutomationPeer() => new KariAutomationPeer(this, AutomationControlType.StatusBar, () => $"{BadgeText}: {Message}", () => IsToastOpen);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ServiceProperty)
        {
            if (change.OldValue is IKariToastService oldSvc)
            {
                oldSvc.ToastRequested -= OnToastRequested;
                oldSvc.DismissRequested -= OnDismissRequested;
            }
            if (change.NewValue is IKariToastService newSvc)
            {
                newSvc.ToastRequested += OnToastRequested;
                newSvc.DismissRequested += OnDismissRequested;
            }
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _dismissCts?.Cancel();
        _dismissCts?.Dispose();
        _dismissCts = null;
    }

    private void OnToastRequested(string badge, string message, KariToastKind kind, int durationMs)
        => Show(badge, message, kind, durationMs);

    private void OnDismissRequested() => Dismiss();

    public void Show(string badge, string message, KariToastKind kind = KariToastKind.Info, int durationMs = 2200)
    {
        void Apply()
        {
            _dismissCts?.Cancel();
            _dismissCts?.Dispose();
            var cts = new CancellationTokenSource();
            _dismissCts = cts;

            BadgeText = badge;
            Message = message;
            Kind = kind;
            IsToastOpen = true;
            ToastOpacity = 1.0;

            _ = DismissLaterAsync(cts, Math.Max(300, durationMs));
        }

        if (Dispatcher.UIThread.CheckAccess())
            Apply();
        else
            Dispatcher.UIThread.Post(Apply);
    }

    public void Dismiss()
    {
        void Apply()
        {
            _dismissCts?.Cancel();
            ToastOpacity = 0.0;
            IsToastOpen = false;
        }

        if (Dispatcher.UIThread.CheckAccess())
            Apply();
        else
            Dispatcher.UIThread.Post(Apply);
    }

    private async Task DismissLaterAsync(CancellationTokenSource cts, int durationMs)
    {
        try
        {
            await Task.Delay(durationMs, cts.Token);
            if (cts.IsCancellationRequested) return;
            ToastOpacity = 0.0;
            await Task.Delay(180, cts.Token);
            if (!cts.IsCancellationRequested)
                IsToastOpen = false;
        }
        catch (TaskCanceledException)
        {
            // Replaced by newer toast
        }
    }

    private void UpdateKindPseudoClasses()
    {
        PseudoClasses.Set(":info", _kind == KariToastKind.Info);
        PseudoClasses.Set(":undo", _kind == KariToastKind.Undo);
        PseudoClasses.Set(":redo", _kind == KariToastKind.Redo);
        PseudoClasses.Set(":success", _kind == KariToastKind.Success);
        PseudoClasses.Set(":warning", _kind == KariToastKind.Warning);
    }
}
