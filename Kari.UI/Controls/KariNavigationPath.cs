#if AVALONIA12
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.VisualTree;

namespace Kari.UI.Controls;

/// <summary>
/// The path in the bar of a <see cref="NavigationPage"/>, for its template: a button for every page below the current one,
/// followed by the header that the template puts in here. The first pages are left out when there is no room for all of them.
/// </summary>
public class KariNavigationPath : Panel
{
    /// <summary>A header as text or data for a second place that shows it. A control can only be in one place, so it becomes null.</summary>
    public static IValueConverter NoControl { get; } = new FuncValueConverter<object?, object?>(header => header is Control ? null : header);

    private NavigationPage? _navigation;
    private IInputElement? _focusedBeforeModal;
    private int _firstShown;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TemplatedParent is not NavigationPage navigation) return;
        _navigation = navigation;
        navigation.PropertyChanged += OnNavigationPropertyChanged;
        navigation.PageInserted += OnPagesChanged;
        navigation.PageRemoved += OnPagesChanged;
        navigation.ModalPushed += OnModalPushed;
        navigation.ModalPopped += OnModalPopped;
        UpdateSteps();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_navigation is not { } navigation) return;
        navigation.PropertyChanged -= OnNavigationPropertyChanged;
        navigation.PageInserted -= OnPagesChanged;
        navigation.PageRemoved -= OnPagesChanged;
        navigation.ModalPushed -= OnModalPushed;
        navigation.ModalPopped -= OnModalPopped;
        (_navigation, _focusedBeforeModal) = (null, null);
    }

    private void OnNavigationPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Page.CurrentPageProperty) UpdateSteps();
    }

    private void OnPagesChanged(object? sender, EventArgs e) => UpdateSteps();

    private void UpdateSteps()
    {
        var pages = _navigation!.NavigationStack.SkipLast(1).ToArray();
        int kept = 0, shown = Children.Count - 1;
        while (kept < shown && kept < pages.Length && Children[kept].Tag == pages[kept]) kept++;
        Children.RemoveRange(kept, shown - kept);
        foreach (var page in pages.Skip(kept))
            Children.Insert(Children.Count - 1, CreateStep(page));
    }

    private Button CreateStep(Page page)
    {
        var step = new Button { Tag = page };
        step.Bind(ThemeProperty, new DynamicResourceExtension("KariNavigationStep"));
        step.Bind(ContentControl.ContentProperty, CompiledBinding.Create((Page p) => p.Header, page, NoControl, targetNullValue: "…"));
        step.Bind(ContentControl.ContentTemplateProperty, CompiledBinding.Create((Page p) => p.HeaderTemplate, page));
        step.Click += (_, _) => _ = _navigation?.PopToPageAsync(page);
        return step;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        int header = Children.Count - 1;
        double width = 0, height = 0;
        _firstShown = header;
        for (int i = header; i >= 0; i--)
        {
            var child = Children[i];
            child.Measure(i == header ? availableSize : Size.Infinity);
            if (i < header)
            {
                bool shown = _firstShown == i + 1 && width + child.DesiredSize.Width <= availableSize.Width;
                KeyboardNavigation.SetIsTabStop(child, shown);
                if (!shown) continue;
                _firstShown = i;
            }
            width += child.DesiredSize.Width;
            height = Math.Max(height, child.DesiredSize.Height);
        }
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0;
        for (int i = 0; i < Children.Count; i++)
        {
            double width = i < _firstShown ? 0 : i == Children.Count - 1 ? Math.Max(0, finalSize.Width - x) : Children[i].DesiredSize.Width;
            Children[i].Arrange(new Rect(x, 0, width, finalSize.Height));
            x += width;
        }
        return finalSize;
    }

    // Avalonia leaves the focus on the page behind the modal one
    private void OnModalPushed(object? sender, ModalPushedEventArgs e)
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (focused is Visual visual && e.Modal.IsVisualAncestorOf(visual)) return;
        _focusedBeforeModal ??= focused;
        FocusManager.FindFirstFocusableElement(e.Modal)?.Focus();
    }

    private void OnModalPopped(object? sender, ModalPoppedEventArgs e)
    {
        if (_navigation!.ModalStack.Count > 0) return;
        _focusedBeforeModal?.Focus();
        _focusedBeforeModal = null;
    }
}
#endif
