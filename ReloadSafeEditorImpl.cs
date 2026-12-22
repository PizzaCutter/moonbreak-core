#nullable enable
#if TOOLS
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// Base of the C# half of a reload-safe editor plugin (the GDScript half is <c>editor_plugin_host.gd</c>).
///
/// Why the split: every C# assembly reload (each rebuild while the editor is open) invalidates C# script
/// instances, so a C# <see cref="EditorPlugin"/> loses its docks and main-screen panels until the editor
/// restarts. A GDScript <c>EditorPlugin</c> survives reloads, so it owns the plugin, keeps one of these
/// nodes as its child and polls <see cref="IsInitialized"/>; when that comes back false (after any reload)
/// it calls the subclass's <c>SetupImpl</c> again, which rebuilds the UI and calls
/// <see cref="MarkInitialized"/>.
///
/// How the reload is detected: <c>_sessionId</c> is a static, so it is re-evaluated each time the assembly
/// loads (a new tick count every reload), while <c>_mySessionId</c> is only set by
/// <see cref="MarkInitialized"/>. Whatever a reload restores into the instance, the two no longer match.
/// </summary>
[Tool]
public abstract partial class ReloadSafeEditorImpl : Node
{
    // Unique value generated when the C# assembly loads. Always different across reloads.
    private static readonly int _sessionId = System.Environment.TickCount;
    // Reset to -1 by field initializer on every reload — never matches _sessionId until MarkInitialized runs.
    private int _mySessionId = -1;

    /// <summary>The GDScript host polls this. False after any C# reload, whatever state survived.</summary>
    public bool IsInitialized() => _mySessionId == _sessionId;

    /// <summary>Call at the end of the subclass's <c>SetupImpl</c>, once the UI is built.</summary>
    protected void MarkInitialized() => _mySessionId = _sessionId;
}
#endif
