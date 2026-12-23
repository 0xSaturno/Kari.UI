using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Kari.UI.Controls;

public enum KariDialogResult
{
    Cancel,
    Primary,
    Destructive
}

/// <summary>
/// Reusable modal confirmation and prompt dialog built on <see cref="KariWindow"/>.
/// Supports a primary CTA, optional destructive button, cancel/Esc handling, icon, and optional custom body content.
/// </summary>
[TemplatePart("PART_PrimaryButton", typeof(Button))]
[TemplatePart("PART_CancelButton", typeof(Button))]
[TemplatePart("PART_DestructiveButton", typeof(Button))]
public class KariDialog : KariWindow
{
    public static readonly StyledProperty<string> HeadingProperty =
        AvaloniaProperty.Register<KariDialog, string>(nameof(Heading), string.Empty);

    public static readonly StyledProperty<string> MessageProperty =
        AvaloniaProperty.Register<KariDialog, string>(nameof(Message), string.Empty);

    public static readonly StyledProperty<Geometry?> DialogIconProperty =
        AvaloniaProperty.Register<KariDialog, Geometry?>(nameof(DialogIcon));

    public static readonly StyledProperty<IBrush?> IconBrushProperty =
        AvaloniaProperty.Register<KariDialog, IBrush?>(nameof(IconBrush));

    public static readonly StyledProperty<string> PrimaryTextProperty =
        AvaloniaProperty.Register<KariDialog, string>(nameof(PrimaryText), "OK");

    public static readonly StyledProperty<string?> CancelTextProperty =
        AvaloniaProperty.Register<KariDialog, string?>(nameof(CancelText), "Cancel");

    public static readonly StyledProperty<string?> DestructiveTextProperty =
        AvaloniaProperty.Register<KariDialog, string?>(nameof(DestructiveText));

    public static readonly StyledProperty<object?> BodyContentProperty =
        AvaloniaProperty.Register<KariDialog, object?>(nameof(BodyContent));

    public string Heading { get => GetValue(HeadingProperty); set => SetValue(HeadingProperty, value); }
    public string Message { get => GetValue(MessageProperty); set => SetValue(MessageProperty, value); }
    public Geometry? DialogIcon { get => GetValue(DialogIconProperty); set => SetValue(DialogIconProperty, value); }
    public IBrush? IconBrush { get => GetValue(IconBrushProperty); set => SetValue(IconBrushProperty, value); }
    public string PrimaryText { get => GetValue(PrimaryTextProperty); set => SetValue(PrimaryTextProperty, value); }
    public string? CancelText { get => GetValue(CancelTextProperty); set => SetValue(CancelTextProperty, value); }
    public string? DestructiveText { get => GetValue(DestructiveTextProperty); set => SetValue(DestructiveTextProperty, value); }
    public object? BodyContent { get => GetValue(BodyContentProperty); set => SetValue(BodyContentProperty, value); }

    protected override Type StyleKeyOverride => typeof(KariDialog);

    private Button? _primaryButton;
    private Button? _cancelButton;
    private Button? _destructiveButton;

    public KariDialog()
    {
        Width = 440;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowAsDialog = true;
        ShowInTaskbar = false;
        TitleBarHeight = 34;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        Opened += (_, _) => _primaryButton?.Focus();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_primaryButton != null) _primaryButton.Click -= OnPrimaryClick;
        if (_cancelButton != null) _cancelButton.Click -= OnCancelClick;
        if (_destructiveButton != null) _destructiveButton.Click -= OnDestructiveClick;

        _primaryButton = e.NameScope.Find<Button>("PART_PrimaryButton");
        _cancelButton = e.NameScope.Find<Button>("PART_CancelButton");
        _destructiveButton = e.NameScope.Find<Button>("PART_DestructiveButton");

        if (_primaryButton != null) _primaryButton.Click += OnPrimaryClick;
        if (_cancelButton != null) _cancelButton.Click += OnCancelClick;
        if (_destructiveButton != null) _destructiveButton.Click += OnDestructiveClick;
    }

    private void OnPrimaryClick(object? sender, RoutedEventArgs e) => Close(KariDialogResult.Primary);
    private void OnDestructiveClick(object? sender, RoutedEventArgs e) => Close(KariDialogResult.Destructive);
    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(KariDialogResult.Cancel);

    /// <summary>
    /// Shows a modal studio dialog and returns <see cref="KariDialogResult.Primary"/>,
    /// <see cref="KariDialogResult.Destructive"/>, or <see cref="KariDialogResult.Cancel"/>.
    /// </summary>
    public static async Task<KariDialogResult> ShowAsync(
        Window owner,
        string title,
        string heading,
        string message,
        Geometry? icon = null,
        string primaryText = "OK",
        string? destructiveText = null,
        string? cancelText = "Cancel",
        object? bodyContent = null)
    {
        var dialog = new KariDialog
        {
            Title = title,
            Heading = heading,
            Message = message,
            DialogIcon = icon,
            PrimaryText = primaryText,
            DestructiveText = destructiveText,
            CancelText = cancelText,
            BodyContent = bodyContent
        };

        var result = await dialog.ShowDialog<KariDialogResult?>(owner);
        return result ?? KariDialogResult.Cancel;
    }

    /// <summary>
    /// Convenience overload that resolves <paramref name="iconResourceKey"/> from application/owner resources.
    /// </summary>
    public static Task<KariDialogResult> ShowAsync(
        Window owner,
        string title,
        string heading,
        string message,
        string iconResourceKey,
        string primaryText = "OK",
        string? destructiveText = null,
        string? cancelText = "Cancel",
        object? bodyContent = null)
    {
        Geometry? icon = null;
        if (!string.IsNullOrWhiteSpace(iconResourceKey) &&
            (owner.TryFindResource(iconResourceKey, out var res) ||
             (Application.Current?.TryFindResource(iconResourceKey, out res) ?? false)) &&
            res is Geometry g)
        {
            icon = g;
        }

        return ShowAsync(owner, title, heading, message, icon, primaryText, destructiveText, cancelText, bodyContent);
    }
}
