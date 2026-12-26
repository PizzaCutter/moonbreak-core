#nullable enable
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// The running game's side of the <see cref="Timeline"/>: turns recording on, records presses in the main window, and
/// opens and closes the <see cref="TimelineWindow"/>. Not an autoload: a plugin that records calls <see cref="Ensure"/>.
/// Does nothing in the editor and in release builds.
///
/// F2 toggles the window. Define an Input Map action <c>timeline_toggle</c> to use something else.
/// </summary>
public partial class TimelineHost : Node
{
    public const string ToggleAction = "timeline_toggle";
    public const Key DefaultToggleKey = Key.F2;

    private static TimelineHost? _instance;

    private TimelineWindow? _window;

    /// <summary>Starts recording if this is a running debug build. Safe to call from every plugin that records.</summary>
    public static void Ensure(SceneTree tree)
    {
        if (_instance != null || Engine.IsEditorHint() || !OS.IsDebugBuild())
        {
            return;
        }
        _instance = new TimelineHost { Name = "TimelineHost", ProcessMode = ProcessModeEnum.Always };
        Timeline.bRecording = true;
        // Deferred: autoloads call this while the root is still adding its children.
        tree.Root.CallDeferred(Node.MethodName.AddChild, _instance);
    }

    /// <summary>Opens or closes the viewer. Returns whether it is open now (always false when nothing is recorded).</summary>
    public static bool Toggle()
    {
        if (_instance == null || !_instance.IsInsideTree())
        {
            return false;
        }
        return _instance.ToggleWindow();
    }

    public override void _ExitTree()
    {
        if (_instance == this)
        {
            _instance = null;
            Timeline.bRecording = false;
        }
    }

    public override void _Input(InputEvent e)
    {
        if (IsToggle(e))
        {
            ToggleWindow();
            GetViewport().SetInputAsHandled();
            return;
        }
        RecordPress(e);
    }

    internal static bool IsToggle(InputEvent e)
    {
        if (!e.IsPressed() || e.IsEcho())
        {
            return false;
        }
        if (InputMap.HasAction(ToggleAction))
        {
            return e.IsActionPressed(ToggleAction);
        }
        return e is InputEventKey { Keycode: DefaultToggleKey };
    }

    private bool ToggleWindow()
    {
        if (_window == null)
        {
            _window = new TimelineWindow();
            AddChild(_window);
        }
        if (_window.Visible)
        {
            _window.Close();
        }
        else
        {
            _window.Open();
        }
        return _window.Visible;
    }

    private void RecordPress(InputEvent e)
    {
        if (!e.IsPressed() || e.IsEcho())
        {
            return;
        }
        switch (e)
        {
            case InputEventMouseButton mouse when !IsWheel(mouse.ButtonIndex):
                RecordClick(mouse);
                break;
            case InputEventKey key:
                // Typed text is nobody's business: only say that someone typed.
                bool bTyping = GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit;
                AddPress(bTyping ? "typing" : key.AsText());
                break;
            case InputEventJoypadButton button:
                AddPress($"gamepad {button.ButtonIndex}");
                break;
        }
    }

    private void RecordClick(InputEventMouseButton mouse)
    {
        Control? hovered = GetViewport().GuiGetHoveredControl();
        string target = hovered == null ? "no UI under the mouse" : $"on {hovered.Name}";
        TimelineEntry entry = AddPress($"{mouse.ButtonIndex} click, {target}");
        entry.Detail("Position", $"{mouse.Position.X:0}, {mouse.Position.Y:0}");
        if (hovered != null)
        {
            entry.Detail("Control", $"{hovered.GetPath()} ({hovered.GetType().Name})");
        }
    }

    private static TimelineEntry AddPress(string what)
    {
        TimelineEntry entry = Timeline.Add(Timeline.InputChannel, "input", bWithCaller: false);
        entry.Note = what;
        return entry;
    }

    private static bool IsWheel(MouseButton button)
    {
        return button is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight;
    }
}
