# Changelog

Additive changes only: a game has one copy of this plugin and every Moonbreak plugin must build against it.

## 0.2.0 (2026-12-26)

- New: `Timeline`, a history of what the game did (any system records to its own channel), and `TimelineWindow`, a
  desktop window that shows it as lanes on a time axis with a filterable list and details. `TimelineHost.Ensure` turns
  it on in running debug builds; F2 or `TimelineHost.Toggle` opens the window.

## 0.1.2 (2026-12-22)

- `SafeLoad`: a resource whose C# script is not `[Tool]` (a placeholder instance in the editor) is now
  reported with a fix hint instead of being skipped silently. New `SafeLoad.IsEditorPlaceholder`.

## 0.1.1 (2026-12-22)

- `tools/compile_matrix.sh`: builds plugins alone in a throwaway project under Nullable x ImplicitUsings x
  {Debug, ExportRelease}; every Moonbreak plugin must come out with 0 warnings in all 8 combos.

## 0.1.0 (2026-12-22)

First release: the helpers the Moonbreak plugins each carried a copy of.
- `FuzzySearch`: `Score`, `GetMatchPositions` (the console's version).
- `MoonbreakSettings`: `Has`, `GetString`, `GetStringOr`, `GetBool`, `GetInt`, `GetFloat`, `GetStringList`,
  `LoadResource<T>`, `Register`; `settings.gd` `register(entries)` for a `plugin.gd`.
- `SafeLoad`: `Load<T>` (+ `out Outcome` overload), `Files`, `Folder<T>`, `EnsureSlash`, `IsUnbound`.
- `ReloadSafeEditorImpl` + `editor_plugin_host.gd`: the C#-reload editor-plugin shim (from the map tool).
- `RealTime.Seconds`, `RealTimeStep`, `CosmeticRandom`.
