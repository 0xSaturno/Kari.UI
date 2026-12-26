using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;

namespace Kari.UI.Controls;

/// <summary>
/// Dark chrome <see cref="Window"/> with extended client area, crisp built-in title bar,
/// native Windows dark DWM frame support, and zero third-party theme dependencies.
/// </summary>
[TemplatePart("PART_TitleBar", typeof(Border))]
[TemplatePart("PART_MinimizeButton", typeof(Button))]
[TemplatePart("PART_MaximizeButton", typeof(Button))]
[TemplatePart("PART_CloseButton", typeof(Button))]
public class KariWindow : Window
{
    public static readonly StyledProperty<double> TitleBarHeightProperty =
        AvaloniaProperty.Register<KariWindow, double>(nameof(TitleBarHeight), 32.0);

    public static readonly StyledProperty<bool> ShowTitleBarProperty =
        AvaloniaProperty.Register<KariWindow, bool>(nameof(ShowTitleBar), true);

    public static readonly StyledProperty<bool> ShowAsDialogProperty =
        AvaloniaProperty.Register<KariWindow, bool>(nameof(ShowAsDialog), false);

    public static readonly StyledProperty<object?> TitleBarContentProperty =
        AvaloniaProperty.Register<KariWindow, object?>(nameof(TitleBarContent));

    public static readonly StyledProperty<IBrush?> TitleBarBackgroundProperty =
        AvaloniaProperty.Register<KariWindow, IBrush?>(nameof(TitleBarBackground));

    public static readonly StyledProperty<IBrush?> TitleBarBorderBrushProperty =
        AvaloniaProperty.Register<KariWindow, IBrush?>(nameof(TitleBarBorderBrush));

    public double TitleBarHeight { get => GetValue(TitleBarHeightProperty); set => SetValue(TitleBarHeightProperty, value); }
    public bool ShowTitleBar { get => GetValue(ShowTitleBarProperty); set => SetValue(ShowTitleBarProperty, value); }
    public bool ShowAsDialog { get => GetValue(ShowAsDialogProperty); set => SetValue(ShowAsDialogProperty, value); }
    public object? TitleBarContent { get => GetValue(TitleBarContentProperty); set => SetValue(TitleBarContentProperty, value); }
    public IBrush? TitleBarBackground { get => GetValue(TitleBarBackgroundProperty); set => SetValue(TitleBarBackgroundProperty, value); }
    public IBrush? TitleBarBorderBrush { get => GetValue(TitleBarBorderBrushProperty); set => SetValue(TitleBarBorderBrushProperty, value); }

    protected override Type StyleKeyOverride => typeof(KariWindow);

    private Border? _titleBar;
    private Button? _minimizeButton;
    private Button? _maximizeButton;
    private Button? _closeButton;

#if AVALONIA12
    // Avalonia 12 draws a title bar over an extended window; an empty theme leaves this one as the only one.
    private static readonly ControlTheme NoDecorations = new(typeof(WindowDrawnDecorations));
#endif

    public KariWindow()
    {
#if AVALONIA12
        // First: Avalonia keeps the buttons it has already made when a theme without any comes later.
        WindowDecorationsTheme = NoDecorations;
#endif
        ExtendClientAreaToDecorationsHint = true;
#if !AVALONIA12
        ExtendClientAreaChromeHints = ExtendClientAreaChromeHints.NoChrome;
#endif
        ExtendClientAreaTitleBarHeightHint = TitleBarHeight;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        TryApplyWindowsDarkChrome();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_titleBar != null) _titleBar.PointerPressed -= OnTitleBarPointerPressed;
        if (_minimizeButton != null) _minimizeButton.Click -= OnMinimizeClick;
        if (_maximizeButton != null) _maximizeButton.Click -= OnMaximizeClick;
        if (_closeButton != null) _closeButton.Click -= OnCloseClick;

        _titleBar = e.NameScope.Find<Border>("PART_TitleBar");
        _minimizeButton = e.NameScope.Find<Button>("PART_MinimizeButton");
        _maximizeButton = e.NameScope.Find<Button>("PART_MaximizeButton");
        _closeButton = e.NameScope.Find<Button>("PART_CloseButton");

        if (_titleBar != null) _titleBar.PointerPressed += OnTitleBarPointerPressed;
        if (_minimizeButton != null) _minimizeButton.Click += OnMinimizeClick;
        if (_maximizeButton != null) _maximizeButton.Click += OnMaximizeClick;
        if (_closeButton != null) _closeButton.Click += OnCloseClick;

        if (SystemDrawsTitleBar && TitleBarContent == null)
            SetCurrentValue(ShowTitleBarProperty, false);
        UpdateCaptionButtons();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TitleBarHeightProperty || change.Property == ShowTitleBarProperty)
        {
            ExtendClientAreaTitleBarHeightHint = ShowTitleBar ? TitleBarHeight : 0;
        }
        else if (change.Property == ShowAsDialogProperty || change.Property == CanResizeProperty)
        {
            UpdateCaptionButtons();
        }
    }

    /// <summary>On Linux, Avalonia leaves the system's title bar on unless the app turns it off, so a second one would show under it.</summary>
    private bool SystemDrawsTitleBar => OperatingSystem.IsLinux() && !IsExtendedIntoWindowDecorations &&
#if AVALONIA12
        WindowDecorations == WindowDecorations.Full;
#else
        SystemDecorations == SystemDecorations.Full;
#endif

    private void UpdateCaptionButtons()
    {
        bool buttons = !SystemDrawsTitleBar;
        if (_minimizeButton != null)
            _minimizeButton.IsVisible = buttons && !ShowAsDialog;
        if (_maximizeButton != null)
            _maximizeButton.IsVisible = buttons && !ShowAsDialog && CanResize;
        if (_closeButton != null)
            _closeButton.IsVisible = buttons;
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;

        if (e.ClickCount == 2 && CanResize && !ShowAsDialog)
        {
            ToggleMaximize();
            e.Handled = true;
            return;
        }

        BeginMoveDrag(e);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeClick(object? sender, RoutedEventArgs e) => ToggleMaximize();
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void TryApplyWindowsDarkChrome()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            var handle = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (handle == IntPtr.Zero) return;

            int dark = 1;
            const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
            const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
            if (DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int)) != 0)
                DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref dark, sizeof(int));
        }
        catch
        {
            // Safe no-op on headless or older Windows builds
        }
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
