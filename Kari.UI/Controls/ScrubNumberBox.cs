using System;
using System.Globalization;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Kari.UI.Controls;

/// <summary>
/// Adobe After Effects / Blender style scrubbable numeric input pill.
/// Drag left/right to scrub smoothly (Shift = fine 0.1x, Alt = fast 5x), or single-click to type an exact value.
/// Reached with Tab, the arrow keys step the value with the same Shift/Alt speeds, and Enter types one.
/// </summary>
[TemplatePart("PART_LabelText", typeof(TextBlock))]
[TemplatePart("PART_ValueText", typeof(TextBlock))]
[TemplatePart("PART_EditBox", typeof(TextBox))]
[PseudoClasses(":dragging", ":editing", ":resettable")]
public class ScrubNumberBox : TemplatedControl
{
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<ScrubNumberBox, string>(nameof(Label), "X");

    public static readonly StyledProperty<IBrush?> LabelAccentProperty =
        AvaloniaProperty.Register<ScrubNumberBox, IBrush?>(nameof(LabelAccent));

    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<ScrubNumberBox, double>(nameof(Value), 0.0, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> StepProperty =
        AvaloniaProperty.Register<ScrubNumberBox, double>(nameof(Step), 1.0);

    public static readonly StyledProperty<string> FormatStringProperty =
        AvaloniaProperty.Register<ScrubNumberBox, string>(nameof(FormatString), "0.#");

    public static readonly StyledProperty<string> SuffixProperty =
        AvaloniaProperty.Register<ScrubNumberBox, string>(nameof(Suffix), string.Empty);

    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<ScrubNumberBox, double>(nameof(Minimum), double.NegativeInfinity);

    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<ScrubNumberBox, double>(nameof(Maximum), double.PositiveInfinity);

    public static readonly StyledProperty<double> DefaultValueProperty =
        AvaloniaProperty.Register<ScrubNumberBox, double>(nameof(DefaultValue), double.NaN);

    public static readonly DirectProperty<ScrubNumberBox, string> FormattedValueProperty =
        AvaloniaProperty.RegisterDirect<ScrubNumberBox, string>(
            nameof(FormattedValue),
            o => o.FormattedValue);

    public string Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public IBrush? LabelAccent { get => GetValue(LabelAccentProperty); set => SetValue(LabelAccentProperty, value); }
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Step { get => GetValue(StepProperty); set => SetValue(StepProperty, value); }
    public string FormatString { get => GetValue(FormatStringProperty); set => SetValue(FormatStringProperty, value); }
    public string Suffix { get => GetValue(SuffixProperty); set => SetValue(SuffixProperty, value); }
    public double Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    /// <summary>What "Reset to Default" in the right-click menu goes back to. NaN, the default, leaves it out of the menu.</summary>
    public double DefaultValue { get => GetValue(DefaultValueProperty); set => SetValue(DefaultValueProperty, value); }

    private string _formattedValue = "0";
    public string FormattedValue
    {
        get => _formattedValue;
        private set => SetAndRaise(FormattedValueProperty, ref _formattedValue, value);
    }

    /// <summary>
    /// Raised when a drag or an arrow key starts to scrub, before the first scrubbed value update.
    /// Useful for snapshotting pre-edit state on undo stacks.
    /// </summary>
    public event EventHandler? DragStarted;

    /// <summary>
    /// Raised when a drag ends, an arrow key is released, or a typed value is committed.
    /// </summary>
    public event EventHandler<double>? ValueCommitted;

    private TextBlock? _labelText;
    private TextBlock? _valueText;
    private TextBox? _editBox;

    private bool _pointerDown;
    private bool _didDrag;
    private bool _isEditing;
    private Point _downPos;
    private double _downValue;
    private bool _tabbedTo;
    private bool _keyScrubbing;

    static ScrubNumberBox() => FocusableProperty.OverrideDefaultValue<ScrubNumberBox>(true);

    public ScrubNumberBox()
    {
        UpdateDisplay();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_editBox != null)
        {
            _editBox.KeyDown -= OnEditBoxKeyDown;
            _editBox.LostFocus -= OnEditBoxLostFocus;
        }

        _labelText = e.NameScope.Find<TextBlock>("PART_LabelText");
        _valueText = e.NameScope.Find<TextBlock>("PART_ValueText");
        _editBox = e.NameScope.Find<TextBox>("PART_EditBox");

        if (_editBox != null)
        {
            _editBox.KeyDown += OnEditBoxKeyDown;
            _editBox.LostFocus += OnEditBoxLostFocus;
            _editBox.IsVisible = _isEditing;
        }

        if (_valueText != null)
            _valueText.IsVisible = !_isEditing;

        UpdateDisplay();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LabelProperty ||
            change.Property == LabelAccentProperty ||
            change.Property == ValueProperty ||
            change.Property == FormatStringProperty ||
            change.Property == SuffixProperty)
        {
            UpdateDisplay();
        }
        if (change.Property == DefaultValueProperty)
            PseudoClasses.Set(":resettable", !double.IsNaN(DefaultValue));
        if (change.Property == ValueProperty)
            (ControlAutomationPeer.FromElement(this) as KariRangeAutomationPeer)?.RaiseValueChanged(change.GetOldValue<double>(), Value);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new KariRangeAutomationPeer(
        this, AutomationControlType.Spinner, () => Label, () => (Value, Minimum, Maximum, Step), SetAndCommit);

    /// <summary>Goes back to <see cref="DefaultValue"/>, if there is one. A text being typed is dropped.</summary>
    public void ResetToDefault()
    {
        if (double.IsNaN(DefaultValue)) return;
        if (_isEditing)
        {
            CancelTextEdit();
            FocusAfterEdit();
        }
        SetAndCommit(DefaultValue);
    }

    private void SetAndCommit(double value)
    {
        DragStarted?.Invoke(this, EventArgs.Empty);
        SetCurrentValue(ValueProperty, Math.Clamp(value, Minimum, Maximum));
        ValueCommitted?.Invoke(this, Value);
    }

    private void UpdateDisplay()
    {
        FormattedValue = Value.ToString(FormatString, CultureInfo.InvariantCulture) + Suffix;

        if (_labelText != null)
        {
            _labelText.Text = Label;
            _labelText.IsVisible = !string.IsNullOrEmpty(Label);
        }

        if (_valueText != null)
            _valueText.Text = FormattedValue;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_isEditing || !IsEnabled) return;

        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;

        _pointerDown = true;
        _didDrag = false;
        _downPos = pt.Position;
        _downValue = Value;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_pointerDown) return;

        var pos = e.GetPosition(this);
        double dx = pos.X - _downPos.X;
        if (!_didDrag && Math.Abs(dx) < 3.0) return;

        if (!_didDrag)
        {
            _didDrag = true;
            PseudoClasses.Set(":dragging", true);
            DragStarted?.Invoke(this, EventArgs.Empty);
        }

        ScrubTo(_downValue + (dx * 0.5) * Step * Speed(e.KeyModifiers));
        e.Handled = true;
    }

    private static double Speed(KeyModifiers keys) => keys.HasFlag(KeyModifiers.Shift) ? 0.1 : keys.HasFlag(KeyModifiers.Alt) ? 5.0 : 1.0;

    private void ScrubTo(double value) => SetCurrentValue(ValueProperty, Math.Clamp(Math.Round(value, 3), Minimum, Maximum));

    // Clicking focuses the box too, but then the arrow keys stay with the app's own shortcuts.
    protected override void OnGotFocus(GotFocusEventArgs e)
    {
        base.OnGotFocus(e);
        if (e.Source == this)
            _tabbedTo = e.NavigationMethod != NavigationMethod.Pointer;
    }

    protected override void OnLostFocus(LostFocusEventArgs e)
    {
        base.OnLostFocus(e);
        EndKeyScrub();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Source != this || !_tabbedTo) return;

        int direction = e.Key switch { Key.Up or Key.Right => 1, Key.Down or Key.Left => -1, _ => 0 };
        if (direction != 0 && !e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (!_keyScrubbing)
                DragStarted?.Invoke(this, EventArgs.Empty);
            _keyScrubbing = true;
            ScrubTo(Value + direction * Step * Speed(e.KeyModifiers));
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            BeginTextEdit();
            e.Handled = true;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key is Key.Up or Key.Right or Key.Down or Key.Left)
            EndKeyScrub();
    }

    private void EndKeyScrub()
    {
        if (!_keyScrubbing) return;
        _keyScrubbing = false;
        ValueCommitted?.Invoke(this, Value);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_pointerDown) return;

        bool wasDrag = _didDrag;
        _pointerDown = false;
        _didDrag = false;
        PseudoClasses.Set(":dragging", false);
        e.Pointer.Capture(null);

        if (wasDrag)
            ValueCommitted?.Invoke(this, Value);
        else
            BeginTextEdit();

        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (!_pointerDown) return;

        bool wasDrag = _didDrag;
        _pointerDown = false;
        _didDrag = false;
        PseudoClasses.Set(":dragging", false);

        if (wasDrag)
            ValueCommitted?.Invoke(this, Value);
    }

    private void OnEditBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitTextEdit();
            FocusAfterEdit();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CancelTextEdit();
            FocusAfterEdit();
            e.Handled = true;
        }
    }

    // The text box disappears with the focus: take it, or keys like Esc no longer reach the flyout or window around
    private void FocusAfterEdit() => Focus(_tabbedTo ? NavigationMethod.Tab : NavigationMethod.Pointer);

    private void OnEditBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (_editBox?.ContextFlyout?.IsOpen != true) // its menu gives the focus back, and needs the text until then
            CommitTextEdit();
    }

    private void BeginTextEdit()
    {
        if (_editBox == null) return;

        _isEditing = true;
        PseudoClasses.Set(":editing", true);
        if (_valueText != null) _valueText.IsVisible = false;
        _editBox.Text = Value.ToString(FormatString, CultureInfo.InvariantCulture);
        _editBox.IsVisible = true;
        _editBox.Focus();
        _editBox.SelectAll();
    }

    private void CommitTextEdit()
    {
        if (!_isEditing) return;

        _isEditing = false;
        PseudoClasses.Set(":editing", false);

        if (_editBox != null)
        {
            if (_editBox.Text != Value.ToString(FormatString, CultureInfo.InvariantCulture) && // left alone, the value keeps the digits it does not show
                double.TryParse(_editBox.Text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                SetCurrentValue(ValueProperty, Math.Clamp(parsed, Minimum, Maximum));
            _editBox.IsVisible = false;
        }

        if (_valueText != null)
            _valueText.IsVisible = true;

        UpdateDisplay();
        ValueCommitted?.Invoke(this, Value);
    }

    private void CancelTextEdit()
    {
        if (!_isEditing) return;

        _isEditing = false;
        PseudoClasses.Set(":editing", false);

        if (_editBox != null)
            _editBox.IsVisible = false;
        if (_valueText != null)
            _valueText.IsVisible = true;
    }
}
