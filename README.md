# Moonbreak Core

The small shared base of the Moonbreak plugins for Godot 4 C#
([console](https://github.com/PizzaCutter/moonbreak-console),
[maptool](https://github.com/PizzaCutter/moonbreak-maptool) and the others): the helpers each of them
used to carry its own copy of. A game has exactly one copy of this folder, so every plugin must work with
it: the API only grows (additive changes, versioned in `CHANGELOG.md`), nothing is renamed or removed.

No game types, no autoload, no settings, no dependencies beyond Godot and the .NET BCL.

## Install

```
git submodule add https://github.com/PizzaCutter/moonbreak-core addons/moonbreak_core
```

Every other Moonbreak plugin needs it; add it first. Build the C# project once. Enabling **Moonbreak Core**
in Project Settings > Plugins is optional: it sets nothing up (the C# compiles with the project either way and
the GDScript helpers are loaded by path), it only keeps the plugin list honest.

Builds warning-free with `<Nullable>` and `<ImplicitUsings>` on or off, in editor and export builds.

## What is in it

| Piece | Files | For |
|---|---|---|
| `FuzzySearch` | `FuzzySearch.cs` | `Score(query, candidate)` (higher = better, -1 = no match; substring beats subsequence) and `GetMatchPositions` for highlighting. One ranking for every search box. |
| `MoonbreakSettings` | `MoonbreakSettings.cs`, `settings.gd` | Read `moonbreak/<plugin>/<key>` with a fallback default (`GetString`, `GetStringOr`, `GetBool`, `GetInt`, `GetFloat`, `GetStringList`, `LoadResource<T>`), and register settings with type + hint (`Register` from C#, `settings.gd`'s `register(entries)` from a `plugin.gd`). |
| `SafeLoad` | `SafeLoad.cs` | `Load<T>(path)` that never throws: re-binds a script-less cached resource (what a C# rebuild leaves in the editor cache) with `CacheMode.Replace`, skips a file that still won't bind with one log line, skips other types silently (or reports them via the `out Outcome` overload). `Files(folder, recursive)` (`.tres`/`.res`, `.remap`-aware), `Folder<T>`, `EnsureSlash`, `IsUnbound`. |
| Reload-safe editor plugin | `ReloadSafeEditorImpl.cs`, `editor_plugin_host.gd` | The GDScript-owned `EditorPlugin` + C# impl node pattern that survives C# assembly reloads (see below). Editor only (`#if TOOLS`). |
| `RealTime`, `RealTimeStep` | `RealTime.cs` | Unscaled time that keeps running through hit-stop (`Engine.TimeScale = 0`) and pause: `RealTime.Seconds`, and a per-frame delta clamped to `MaxStep` (0.1 s) so a breakpoint never integrates one giant step. |
| `CosmeticRandom` | `CosmeticRandom.cs` | A randomized stream for cosmetics (shake noise, damage-number scatter): `Randf`, `RandfRange`, `RandiRange`, `Randi`, so they never draw from the seeded gameplay stream (`GD.Randf`) and shift a replay. Backed by `System.Random.Shared`, not a Godot object (a static Godot object makes the engine report leaks at exit); an API that takes a `RandomNumberGenerator` keeps its own node-owned instance. |
| Debug timeline | `timeline/` | `Timeline.Add(channel, name)` records what happened (sounds, effects, animation triggers), `TimelineWindow` shows the history (see below). Running debug builds only. |

## API in five lines

```csharp
int score = FuzzySearch.Score("fbol", "fire_bolt");                       // -1 = no match
float duck = MoonbreakSettings.GetFloat("moonbreak/audio/quiet_duck_db", -16f); // fallback when the key is missing
ActionDef? def = SafeLoad.Load<ActionDef>("res://Actions/fire.tres");      // null instead of InvalidCastException
float dt = _clock.Next();                                                   // RealTimeStep: unscaled, clamped
float pitch = CosmeticRandom.RandfRange(0.95f, 1.05f);                      // never GD.Randf for cosmetics
```

## Settings from a plugin.gd

Check that core is installed before loading anything from it, so a missing submodule is one clear error
instead of a parse failure:

```gdscript
const CORE_DIR := "res://addons/moonbreak_core/"
const SETTINGS := [
	["moonbreak/myplugin/size", TYPE_INT, 8, PROPERTY_HINT_RANGE, "0,64"],    # [key, type, default, hint, hint_string, basic?]
]
func _enter_tree() -> void:
	if not FileAccess.file_exists(CORE_DIR + "settings.gd"):
		push_error("My Plugin needs Moonbreak Core: git submodule add https://github.com/PizzaCutter/moonbreak-core addons/moonbreak_core")
		return
	load(CORE_DIR + "settings.gd").register(SETTINGS)
```

A setting is written only when missing and gets its default as initial value, so `project.godot` stores it
only once it differs. The C# side reads it with the same default as fallback.

## Reload-safe editor plugin

A C# `EditorPlugin` loses its docks and panels on every C# rebuild while the editor is open. The fix: the
plugin's `plugin.gd` stays the `EditorPlugin`, and the C# side is a child node that gets rebuilt.

```csharp
[Tool]
public partial class MyToolImpl : ReloadSafeEditorImpl
{
    public void SetupImpl() { /* build the dock / main-screen panel */ MarkInitialized(); }
}
```

```gdscript
var _host
func _enter_tree() -> void:
	_host = load("res://addons/moonbreak_core/editor_plugin_host.gd").new(self, "res://addons/my_tool/MyToolImpl.cs")
	_setup()
func _process(_d: float) -> void:
	if _host.needs_setup(): _setup()
func _setup() -> void:
	var impl = _host.ensure_impl()
	if impl != null and impl.has_method("SetupImpl"): impl.SetupImpl()
func _exit_tree() -> void:
	_host.free_impl()
```

`IsInitialized()` compares a per-instance id set by `MarkInitialized()` against a static id that is new on
every assembly load, so it turns false after any reload. `ensure_impl()` reuses a still-valid impl node
(its exported fields survive a reload and can carry UI state) and creates a fresh one only when it is gone.

## Debug timeline

A history of the last 4000 things the game did, to look back at after something went wrong. A plugin or game records to
its own channel; the viewer needs no changes for a new one.

```csharp
TimelineHost.Ensure(GetTree());                  // once, e.g. in an autoload's _Ready; does nothing in the editor and in release builds
if (Timeline.bRecording)                         // keeps the cost out of release builds
{
    TimelineEntry entry = Timeline.Add("vfx", "explosion").Lasting(0.8);   // a lane "explosion" in channel "vfx"
    entry.Note = "large";                        // shown in the list row
    entry.Detail("Scale", "1.5");                // a line in the detail pane
    entry.Replay = () => SpawnExplosion();       // optional Replay button
}
Timeline.Add("vfx", "sparks").Problem(TimelineStatus.Dropped, "pool is empty");   // asked for, did not happen
TimelineHost.Toggle();                           // open or close the window from a console command or button
```

Something without a known end is `Lasting(TimelineEntry.Open)` until `Finish()`. Each entry stores the game code that
asked for it; engine and `Moonbreak.*` frames are left out, and so is any game helper marked `[StackTraceHidden]`.
Mouse, key and gamepad presses in the main window are recorded as channel `input` (inside a text field only that
someone typed), so a press with nothing after it shows up too.

The window: F2 opens and closes it (Input Map action `timeline_toggle` to change that). It follows the game while
*Live*; picking an entry or dragging the lanes freezes it, Space goes back to live. Wheel = zoom, wheel over the lane
names or with Shift = scroll the lanes, Up / Down = step through the list, Ctrl +/- = window scale.

## Hooks a game implements

None. Games may use the helpers directly (a game-side registry over `SafeLoad`, cosmetic rolls from
`CosmeticRandom`), but nothing here calls back into a game.

## Used by

moonbreak-console (`FuzzySearch`, `MoonbreakSettings`, `RealTime`), moonbreak-maptool (`FuzzySearch`, the
reload-safe editor plugin) and the other Moonbreak plugins.

## License

MIT, see `LICENSE`.
