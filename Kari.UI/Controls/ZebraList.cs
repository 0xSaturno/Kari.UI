using Avalonia;
using Avalonia.Controls;

namespace Kari.UI.Controls;

/// <summary>
/// Attached helper that tags <see cref="ItemsControl"/> / <see cref="ListBox"/> containers with the
/// <c>zebraOdd</c> class based on their true data index — stays 100% accurate under
/// <see cref="VirtualizingStackPanel"/> recycling, scrolling, filtering, and reordering.
/// </summary>
public static class ZebraList
{
    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<ItemsControl, bool>("Enabled", typeof(ZebraList));

    static ZebraList()
    {
        EnabledProperty.Changed.AddClassHandler<ItemsControl>(OnEnabledChanged);
    }

    public static bool GetEnabled(ItemsControl element) => element.GetValue(EnabledProperty);
    public static void SetEnabled(ItemsControl element, bool value) => element.SetValue(EnabledProperty, value);

    private static void OnEnabledChanged(ItemsControl control, AvaloniaPropertyChangedEventArgs e)
    {
        control.ContainerPrepared -= OnContainerPrepared;
        control.ContainerIndexChanged -= OnContainerIndexChanged;
        control.ContainerClearing -= OnContainerClearing;

        if (e.NewValue is true)
        {
            control.ContainerPrepared += OnContainerPrepared;
            control.ContainerIndexChanged += OnContainerIndexChanged;
            control.ContainerClearing += OnContainerClearing;

            int count = control.ItemCount;
            for (int i = 0; i < count; i++)
            {
                if (control.ContainerFromIndex(i) is { } container)
                    container.Classes.Set("zebraOdd", (i & 1) == 1);
            }
        }
    }

    private static void OnContainerPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        e.Container.Classes.Set("zebraOdd", (e.Index & 1) == 1);
    }

    private static void OnContainerIndexChanged(object? sender, ContainerIndexChangedEventArgs e)
    {
        e.Container.Classes.Set("zebraOdd", (e.NewIndex & 1) == 1);
    }

    private static void OnContainerClearing(object? sender, ContainerClearingEventArgs e)
    {
        e.Container.Classes.Remove("zebraOdd");
    }
}
