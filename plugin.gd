@tool
extends EditorPlugin

# Moonbreak Core has nothing to set up: no autoload, no settings, no editor UI. Its C# compiles with the
# project whether or not the plugin is enabled, and its GDScript helpers (settings.gd,
# editor_plugin_host.gd) are loaded by path by the plugins that use them. Enabling it only keeps the
# plugin list honest about what is installed.
