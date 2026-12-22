@tool
extends RefCounted

# ProjectSettings registration for a plugin's plugin.gd (the GDScript side of MoonbreakSettings.cs).
# Load it by path after checking Moonbreak Core is installed (a preload would make the plugin script
# fail to parse instead of saying what is missing):
#
#   load("res://addons/moonbreak_core/settings.gd").register(SETTINGS)
#
# Each entry: [key, type, default, hint, hint_string] with an optional 6th "basic" bool (show without
# Advanced Settings). Written only when missing, with the default as initial value, so project.godot only
# stores a key once it differs from the default. The C# side reads the same keys with the same defaults as
# fallback (MoonbreakSettings.Get*), which is why both lists must stay in sync.

static func register(entries: Array) -> void:
	for entry in entries:
		var key: String = entry[0]
		if not ProjectSettings.has_setting(key):
			ProjectSettings.set_setting(key, entry[2])
		ProjectSettings.set_initial_value(key, entry[2])
		if entry.size() > 5 and entry[5]:
			ProjectSettings.set_as_basic(key, true)
		ProjectSettings.add_property_info({"name": key, "type": entry[1], "hint": entry[3], "hint_string": entry[4]})
