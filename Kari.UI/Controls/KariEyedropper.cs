using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Kari.UI.Controls;

/// <summary>
/// Picks a color from anywhere in the app's window, with a round magnifier at the pointer. Click to pick, Escape or a right click to cancel.
/// </summary>
// shortcut: picks from a still picture of this one window. For the whole screen it needs a screen capture per platform.
public sealed class KariEyedropper : Control
{
    private const int Pixels = 11;
    private const double Radius = 44;

    private readonly TopLevel _window;
    private readonly WriteableBitmap _picture;
    private readonly TaskCompletionSource<Color?> _result = new();
    private Point? _pointer;

    private KariEyedropper(TopLevel window)
    {
        _window = window;
        _picture = Capture(window);
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.None);
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
    }

    /// <summary>Lets the user pick a color from the window that <paramref name="visual"/> is in. Null when they cancel.</summary>
    public static async Task<Color?> PickAsync(Visual visual)
    {
        var window = TopLevel.GetTopLevel(visual);
        while (window is PopupRoot popup) window = popup.ParentTopLevel; // from a flyout, pick from the window behind it
        if (window == null || OverlayLayer.GetOverlayLayer(window) is not { } layer) return null;

        var focused = window.FocusManager?.GetFocusedElement();
        var dropper = new KariEyedropper(window) { Width = window.ClientSize.Width, Height = window.ClientSize.Height };
        layer.Children.Add(dropper);
        dropper.Focus();
        try
        {
            return await dropper._result.Task;
        }
        finally
        {
            layer.Children.Remove(dropper);
            dropper._picture.Dispose();
            focused?.Focus();
        }
    }

    private static WriteableBitmap Capture(TopLevel window)
    {
        double scale = window.RenderScaling;
        using var target = new RenderTargetBitmap(PixelSize.FromSize(window.ClientSize, scale), new Vector(96, 96) * scale);
        target.Render(window);
        using var file = new MemoryStream(); // a render target cannot be read directly
        target.Save(file);
        file.Position = 0;
        return WriteableBitmap.Decode(file);
    }

    private PixelPoint PixelAt(Point point)
    {
        var pixel = PixelPoint.FromPoint(point, _window.RenderScaling);
        return new PixelPoint(Math.Clamp(pixel.X, 0, _picture.PixelSize.Width - 1), Math.Clamp(pixel.Y, 0, _picture.PixelSize.Height - 1));
    }

    private Color ColorAt(PixelPoint pixel)
    {
        using var buffer = _picture.Lock();
        int value = Marshal.ReadInt32(buffer.Address, pixel.Y * buffer.RowBytes + pixel.X * 4);
        var color = Color.FromUInt32((uint)value);
        return buffer.Format == PixelFormat.Rgba8888 ? Color.FromRgb(color.B, color.G, color.R) : Color.FromRgb(color.R, color.G, color.B);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _pointer = e.GetPosition(_window);
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointer = null;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Handled = true;
        bool left = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed;
        _result.TrySetResult(left ? ColorAt(PixelAt(e.GetPosition(_window))) : null);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled = true;
        if (e.Key == Key.Escape) _result.TrySetResult(null);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _result.TrySetResult(null);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (_pointer is not { } pointer || _window.TranslatePoint(pointer, this) is not { } center) return;

        var pixel = PixelAt(pointer);
        var color = ColorAt(pixel);
        const double cell = Radius * 2 / Pixels;
        var lens = new Rect(center.X - Radius, center.Y - Radius, Radius * 2, Radius * 2);
        using (context.PushGeometryClip(new EllipseGeometry(lens)))
        {
            context.FillRectangle(Brushes.Black, lens);
            context.DrawImage(_picture, new Rect(pixel.X - Pixels / 2, pixel.Y - Pixels / 2, Pixels, Pixels), lens);
        }
        context.DrawEllipse(null, new Pen(Brushes.Black, 9), center, Radius + 2, Radius + 2);
        context.DrawEllipse(null, new Pen(new SolidColorBrush(color), 5), center, Radius + 2, Radius + 2);
        var middle = new Rect(center.X - cell / 2, center.Y - cell / 2, cell, cell);
        context.DrawRectangle(new Pen(Brushes.Black, 1), middle.Inflate(1));
        context.DrawRectangle(new Pen(Brushes.White, 1), middle);
    }
}
