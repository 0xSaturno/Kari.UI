using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Kari.UI.Controls;

/// <summary>An action the user can run from a <see cref="KariCommandPalette"/> or a <see cref="KariOrbitMenu"/>.</summary>
public class KariCommand(string title, Action run)
{
    public KariCommand(string title, ICommand command, object? parameter = null)
        : this(title, () => command.Execute(parameter)) => CanRun = () => command.CanExecute(parameter);

    public string Title { get; } = title;
    public Geometry? Icon { get; init; }

    /// <summary>Shown next to the title, like "Ctrl+E". The app itself handles the keys.</summary>
    public string? Shortcut { get; init; }

    /// <summary>Asked each time the palette or menu opens. Null means always.</summary>
    public Func<bool>? CanRun { get; init; }

    public void Run() => run();
}

/// <summary>A search result of <see cref="KariCommandPalette"/>.</summary>
public sealed class KariCommandMatch
{
    internal KariCommandMatch(KariCommand command, int score, IReadOnlyCollection<int> hits)
    {
        Command = command;
        Score = score;
        Keys = command.Shortcut?.Split('+', StringSplitOptions.RemoveEmptyEntries) ?? [];
        for (int i = 0; i < command.Title.Length; i++)
        {
            var letter = new Run(command.Title[i].ToString());
            if (hits.Contains(i)) letter.Classes.Add("hit");
            Title.Add(letter);
        }
    }

    public KariCommand Command { get; }
    public string[] Keys { get; }
    public InlineCollection Title { get; } = [];
    internal int Score { get; }
}

/// <summary>
/// Search box over all actions of the app. Put it last in the window's root panel and set <see cref="IsOpen"/>: the search field has
/// the focus at once, so the user can type right away. Up and Down choose, Enter or a click runs, Escape closes and gives the focus back.
/// </summary>
[TemplatePart("PART_Backdrop", typeof(Panel))]
[TemplatePart("PART_SearchBox", typeof(TextBox))]
[TemplatePart("PART_List", typeof(ListBox))]
[PseudoClasses(":open", ":empty")]
public class KariCommandPalette : TemplatedControl
{
    public static readonly StyledProperty<IEnumerable<KariCommand>?> CommandsProperty =
        AvaloniaProperty.Register<KariCommandPalette, IEnumerable<KariCommand>?>(nameof(Commands));

    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<KariCommandPalette, bool>(nameof(IsOpen), defaultBindingMode: BindingMode.TwoWay);

    public IEnumerable<KariCommand>? Commands { get => GetValue(CommandsProperty); set => SetValue(CommandsProperty, value); }
    public bool IsOpen { get => GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

    private Panel? _backdrop;
    private TextBox? _searchBox;
    private ListBox? _list;
    private IInputElement? _focusedBefore;
    private KariCommand[] _available = [];

    public KariCommandPalette() => AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);

    protected override AutomationPeer OnCreateAutomationPeer() =>
        new KariAutomationPeer(this, AutomationControlType.Group, () => "Command palette", () => IsOpen);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _backdrop = e.NameScope.Find<Panel>("PART_Backdrop");
        _searchBox = e.NameScope.Find<TextBox>("PART_SearchBox");
        _list = e.NameScope.Find<ListBox>("PART_List");

        if (_backdrop != null)
            _backdrop.PointerPressed += (_, args) =>
            {
                if (args.Source == _backdrop) SetCurrentValue(IsOpenProperty, false);
            };
        if (_searchBox != null)
            _searchBox.TextChanged += (_, _) => Search();
        if (_list != null)
        {
            _list.PointerMoved += (_, args) => // not PointerEntered: rows that scroll under a resting pointer must not be picked
            {
                if ((args.Source as Visual)?.FindAncestorOfType<ListBoxItem>(true) is { } row) _list.SelectedIndex = _list.IndexFromContainer(row);
            };
            _list.Tapped += (_, args) =>
            {
                if ((args.Source as Visual)?.FindAncestorOfType<ListBoxItem>(true) != null) RunSelected();
            };
        }
        UpdateOpen();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsOpenProperty) UpdateOpen();
    }

    private void UpdateOpen()
    {
        PseudoClasses.Set(":open", IsOpen);
        if (_backdrop == null || _searchBox == null || _backdrop.IsVisible == IsOpen) return;
        if (IsOpen)
        {
            _focusedBefore = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            _available = Commands?.Where(c => c.CanRun?.Invoke() != false).ToArray() ?? [];
            _searchBox.Text = "";
            Search();
            _backdrop.IsVisible = true;
            _searchBox.Focus();
        }
        else
        {
            _backdrop.IsVisible = false;
            _focusedBefore?.Focus();
            _focusedBefore = null;
        }
    }

    private void Search()
    {
        if (_list == null) return;
        string query = _searchBox?.Text?.Trim() ?? "";
        var matches = _available.Select(c => Match(c, query)).OfType<KariCommandMatch>().OrderBy(m => m.Score).ToArray();
        _list.ItemsSource = matches;
        _list.SelectedIndex = matches.Length > 0 ? 0 : -1;
        PseudoClasses.Set(":empty", matches.Length == 0);
    }

    /// <summary>Finds the query in the title: best at the start of a word, then anywhere, then its letters in order with gaps.</summary>
    private static KariCommandMatch? Match(KariCommand command, string query)
    {
        string title = command.Title;
        int found = -1;
        for (int at = -1; (at = title.IndexOf(query, at + 1, StringComparison.CurrentCultureIgnoreCase)) >= 0 && at < title.Length;)
        {
            if (found < 0) found = at;
            if (at > 0 && char.IsLetterOrDigit(title[at - 1])) continue;
            return new KariCommandMatch(command, at, Enumerable.Range(at, query.Length).ToArray());
        }
        if (found >= 0) return new KariCommandMatch(command, 1000 + found, Enumerable.Range(found, query.Length).ToArray());

        var hits = new List<int>();
        int score = 2000;
        foreach (char letter in query.Where(c => !char.IsWhiteSpace(c)))
        {
            int last = hits.Count > 0 ? hits[^1] : -1;
            int next = title.IndexOf(letter.ToString(), last + 1, StringComparison.CurrentCultureIgnoreCase);
            if (next < 0) return null;
            if (next != last + 1) score += next - last + 3;
            hits.Add(next);
        }
        return new KariCommandMatch(command, score, hits);
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsOpen || _list == null) return;
        int count = _list.ItemCount, index = _list.SelectedIndex;
        switch (e.Key)
        {
            case Key.Escape: SetCurrentValue(IsOpenProperty, false); break;
            case Key.Enter: RunSelected(); break;
            case Key.Tab: break; // the focus stays in the search field
            case Key.Down when count > 0: _list.SelectedIndex = (index + 1) % count; break;
            case Key.Up when count > 0: _list.SelectedIndex = (index - 1 + count) % count; break;
            case Key.PageDown when count > 0: _list.SelectedIndex = Math.Min(count - 1, index + 8); break;
            case Key.PageUp when count > 0: _list.SelectedIndex = Math.Max(0, index - 8); break;
            default: return;
        }
        e.Handled = true;
    }

    private void RunSelected()
    {
        if (_list?.SelectedItem is not KariCommandMatch match) return;
        SetCurrentValue(IsOpenProperty, false); // first, so that an action which moves the focus keeps it
        match.Command.Run();
    }
}
