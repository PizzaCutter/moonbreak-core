#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// The viewer of the <see cref="Timeline"/>, in its own desktop window next to the game: <see cref="TimelineLanes"/> on top,
/// <see cref="TimelineList"/> below it, details of the picked entry on the right. Opened by <see cref="TimelineHost"/>.
///
/// Live, it follows the game. Picking an entry or dragging through time freezes the view on what is in it, while
/// recording goes on; "Live" (or Space) jumps back to now.
/// </summary>
public partial class TimelineWindow : Window
{
    // Often enough to look smooth, without redrawing at the full rate of the game.
    private const double RefreshSeconds = 1.0 / 30.0;
    private const float MinScale = 0.75f;
    private const float MaxScale = 3f;
    private const float ScaleStep = 0.25f;

    private readonly TimelineLanes _lanes = new();
    private readonly TimelineList _list = new();
    private readonly RichTextLabel _details = new();
    private readonly LineEdit _search = new();
    private readonly Button _live = new();
    private readonly CheckBox _problemsOnly = new();
    private readonly HBoxContainer _channelRow = new();
    private readonly Button _replay = new();
    private readonly Button _copy = new();
    private readonly Label _status = new();

    private readonly List<string> _channels = new();
    private readonly HashSet<string> _hiddenChannels = new();
    // What the view is made from: the live history, or a copy of it from the moment the view was frozen.
    private readonly List<TimelineEntry> _source = new();
    private long _sourceTotal;
    private List<TimelineEntry> _shown = new();
    private TimelineEntry? _selected;
    private bool _bLive = true;
    private double _nextRefresh;

    public TimelineWindow()
    {
        Title = "Timeline";
        Size = new Vector2I(1240, 680);
        MinSize = new Vector2I(520, 320);
        Visible = false;
        // A desktop window even when the game embeds its sub-windows: it has to fit beside a small game window.
        ForceNative = true;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        Theme = MakeTheme();
        CloseRequested += Close;
        WindowInput += OnWindowInput;

        Panel background = new();
        background.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = TimelineStyle.Header });
        AddFullRect(background);

        VBoxContainer column = new();
        AddFullRect(column);
        column.AddChild(BuildToolbar());

        VSplitContainer rows = new() { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        column.AddChild(rows);
        Fill(_lanes);
        rows.AddChild(_lanes);

        HSplitContainer lower = new();
        Fill(lower);
        rows.AddChild(lower);
        Fill(_list);
        _list.SizeFlagsStretchRatio = 2f;
        lower.AddChild(_list);
        lower.AddChild(BuildDetailPane());

        _lanes.EntryPicked += Select;
        _lanes.Scrubbed += Freeze;
        _list.EntryPicked += Select;
        ShowDetails();
    }

    public void Open()
    {
        Show();
        SetLive(true);
        GrabFocus();
    }

    public void Close()
    {
        Hide();
        // Nothing to look at: don't keep a second copy of the history alive.
        _source.Clear();
        _shown = new List<TimelineEntry>();
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }
        double now = RealTime.Seconds;
        if (now < _nextRefresh)
        {
            return;
        }
        _nextRefresh = now + RefreshSeconds;
        if (_bLive)
        {
            _lanes.ViewEnd = now;
            Refresh();
        }
        else
        {
            UpdateStatus();
        }
    }

    // --- Layout ---

    // The project's own theme (a pixel font, textured buttons) is not made for a dense tool window.
    private static Theme MakeTheme()
    {
        Theme theme = (Theme)ThemeDB.GetDefaultTheme().Duplicate();
        theme.DefaultFont = TimelineStyle.Font;
        theme.DefaultFontSize = TimelineStyle.FontSize;
        // The default theme also sets sizes per control type, which would win over the line above.
        foreach (string type in theme.GetFontSizeTypeList())
        {
            foreach (string name in theme.GetFontSizeList(type))
            {
                theme.SetFontSize(name, type, TimelineStyle.FontSize);
            }
        }
        return theme;
    }

    private void AddFullRect(Control control)
    {
        AddChild(control);
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private static void Fill(Control control)
    {
        control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        control.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
    }

    private Control BuildToolbar()
    {
        HBoxContainer bar = new();
        bar.AddThemeConstantOverride("separation", 10);

        _live.Text = "Live";
        _live.ToggleMode = true;
        _live.TooltipText = "Follow the game (Space). Off = frozen; recording goes on.";
        _live.Toggled += SetLive;
        bar.AddChild(_live);

        Button clear = new() { Text = "Clear" };
        clear.Pressed += OnClear;
        bar.AddChild(clear);

        _search.PlaceholderText = "Filter by name, reason or file";
        _search.CustomMinimumSize = new Vector2(240f, 0f);
        _search.ClearButtonEnabled = true;
        _search.TextChanged += _ => Refresh();
        bar.AddChild(_search);

        _problemsOnly.Text = "Problems only";
        _problemsOnly.Toggled += _ => Refresh();
        bar.AddChild(_problemsOnly);

        bar.AddChild(new VSeparator());
        bar.AddChild(_channelRow);

        _status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _status.HorizontalAlignment = HorizontalAlignment.Right;
        _status.ClipText = true;
        bar.AddChild(_status);
        return bar;
    }

    private Control BuildDetailPane()
    {
        VBoxContainer pane = new();
        Fill(pane);
        Fill(_details);
        _details.SelectionEnabled = true;
        _details.FocusMode = Control.FocusModeEnum.Click;
        pane.AddChild(_details);

        HBoxContainer buttons = new();
        _replay.Text = "Replay";
        _replay.Pressed += () => _selected?.Replay?.Invoke();
        buttons.AddChild(_replay);
        _copy.Text = "Copy";
        _copy.Pressed += () => DisplayServer.ClipboardSet(_details.Text);
        buttons.AddChild(_copy);
        pane.AddChild(buttons);
        return pane;
    }

    private void AddChannel(string channel)
    {
        // Input first: its lane is the reference for everything under it.
        int index = channel == Timeline.InputChannel ? 0 : _channels.Count;
        _channels.Insert(index, channel);

        CheckBox toggle = new() { Text = channel, ButtonPressed = true };
        toggle.Toggled += bOn => SetChannelShown(channel, bOn);
        _channelRow.AddChild(toggle);
        _channelRow.MoveChild(toggle, index);
    }

    private void SetChannelShown(string channel, bool bShown)
    {
        if (bShown)
        {
            _hiddenChannels.Remove(channel);
        }
        else
        {
            _hiddenChannels.Add(channel);
        }
        Refresh();
    }

    // --- Content ---

    private void Refresh()
    {
        if (_bLive)
        {
            _source.Clear();
            _source.AddRange(Timeline.Entries);
            _sourceTotal = Timeline.TotalRecorded;
        }

        List<TimelineEntry> shown = new();
        foreach (TimelineEntry entry in _source)
        {
            if (!_channels.Contains(entry.Channel))
            {
                AddChannel(entry.Channel);
            }
            if (IsShown(entry))
            {
                shown.Add(entry);
            }
        }
        _shown = shown;
        _lanes.Show(_shown, _channels, _selected);
        _list.Show(_shown, _channels, _selected, _bLive);
        UpdateStatus();
    }

    // Input ignores the text and problem filters: "what did I press just before this" is why it is recorded.
    private bool IsShown(TimelineEntry entry)
    {
        if (_hiddenChannels.Contains(entry.Channel))
        {
            return false;
        }
        if (entry.Channel == Timeline.InputChannel)
        {
            return true;
        }
        if (_problemsOnly.ButtonPressed && entry.Status == TimelineStatus.Ok)
        {
            return false;
        }
        string query = _search.Text.Trim();
        return query.Length == 0
            || Matches(entry.Name, query)
            || Matches(entry.Note, query)
            || Matches(entry.CallStack, query);
    }

    private static bool Matches(string text, string query) => text.Contains(query, StringComparison.OrdinalIgnoreCase);

    private void UpdateStatus()
    {
        if (_bLive)
        {
            _status.Text = $"{_shown.Count} of {_source.Count}  ";
            return;
        }
        long missed = Timeline.TotalRecorded - _sourceTotal;
        _status.Text = $"Frozen, {missed} new since  ";
    }

    private void SetLive(bool bLive)
    {
        _bLive = bLive;
        _live.SetPressedNoSignal(bLive);
        Refresh();
    }

    private void Freeze()
    {
        if (_bLive)
        {
            SetLive(false);
        }
    }

    private void OnClear()
    {
        Timeline.Clear();
        _selected = null;
        ShowDetails();
        SetLive(true);
    }

    private void Select(TimelineEntry entry)
    {
        _selected = entry;
        Freeze();
        Refresh();
        _lanes.Reveal(entry);
        _list.Reveal(entry);
        ShowDetails();
    }

    private void ShowDetails()
    {
        _replay.Visible = _selected?.Replay != null;
        _copy.Visible = _selected != null;
        _details.Text = _selected == null ? "Pick an entry to see its details." : Describe(_selected);
    }

    private static string Describe(TimelineEntry entry)
    {
        StringBuilder text = new();
        text.AppendLine($"{entry.Name}  ({entry.Channel})");
        if (entry.Status != TimelineStatus.Ok)
        {
            text.AppendLine($"{entry.Status}: {entry.Note}");
        }
        else if (entry.Note.Length > 0)
        {
            text.AppendLine(entry.Note);
        }
        text.AppendLine();
        text.AppendLine($"Time: {TimelineStyle.FormatTime(entry.Start, "00.000")}, frame {entry.Frame}");
        if (entry.IsOpen)
        {
            text.AppendLine("Length: still going on");
        }
        else if (entry.End > entry.Start)
        {
            text.AppendLine(FormattableString.Invariant($"Length: {entry.End - entry.Start:0.00} s"));
        }
        foreach (KeyValuePair<string, string> detail in entry.Details)
        {
            text.AppendLine($"{detail.Key}: {detail.Value}");
        }
        if (entry.CallStack.Length > 0)
        {
            text.AppendLine();
            text.AppendLine("Called from:");
            text.AppendLine(entry.CallStack);
        }
        return text.ToString();
    }

    // --- Keys ---

    private void OnWindowInput(InputEvent e)
    {
        if (TimelineHost.IsToggle(e))
        {
            SetInputAsHandled();
            Close();
            return;
        }
        if (e is not InputEventKey { Pressed: true } key)
        {
            return;
        }
        if (key.Keycode == Key.Space && !_search.HasFocus())
        {
            SetInputAsHandled();
            SetLive(!_bLive);
        }
        else if (key.CtrlPressed && (key.Keycode is Key.Equal or Key.KpAdd))
        {
            Rescale(ScaleStep);
        }
        else if (key.CtrlPressed && (key.Keycode is Key.Minus or Key.KpSubtract))
        {
            Rescale(-ScaleStep);
        }
    }

    private void Rescale(float change)
    {
        SetInputAsHandled();
        ContentScaleFactor = Mathf.Clamp(ContentScaleFactor + change, MinScale, MaxScale);
    }
}
