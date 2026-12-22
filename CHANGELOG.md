# Changelog

Additive changes only: a game has one copy of this plugin and every Moonbreak plugin must build against it.

## 0.1.0 (2026-12-22)

First release: the helpers the Moonbreak plugins each carried a copy of.
- `FuzzySearch`: `Score`, `GetMatchPositions` (the console's version).
- `MoonbreakSettings`: `Has`, `GetString`, `GetStringOr`, `GetBool`, `GetInt`, `GetFloat`, `GetStringList`,
  `LoadResource<T>`, `Register`; `settings.gd` `register(entries)` for a `plugin.gd`.
- `SafeLoad`: `Load<T>` (+ `out Outcome` overload), `Files`, `Folder<T>`, `EnsureSlash`, `IsUnbound`.
- `ReloadSafeEditorImpl` + `editor_plugin_host.gd`: the C#-reload editor-plugin shim (from the map tool).
- `RealTime.Seconds`, `RealTimeStep`, `CosmeticRandom`.
