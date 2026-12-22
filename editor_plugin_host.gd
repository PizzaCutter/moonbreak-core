@tool
extends RefCounted

# The persistent half of a reload-safe C# editor plugin (C# half: ReloadSafeEditorImpl.cs). A C# script
# instance is invalidated by every assembly reload, so the plugin's GDScript EditorPlugin keeps one of
# these and lets it own the C# impl node:
#
#   var _host = load("res://addons/moonbreak_core/editor_plugin_host.gd").new(self, "res://addons/x/XImpl.cs")
#   func _process(_d): if _host.needs_setup(): _setup()
#   func _setup(): var impl = _host.ensure_impl(); if impl != null and impl.has_method("SetupImpl"): impl.SetupImpl()
#   func _exit_tree(): _host.free_impl()
#
# Load it by path after checking Moonbreak Core is installed (a preload would make the plugin script fail
# to parse instead of saying what is missing).

var _plugin: EditorPlugin
var _impl_path: String
var impl: Node = null

func _init(plugin: EditorPlugin, impl_path: String) -> void:
	_plugin = plugin
	_impl_path = impl_path

# True when the impl is gone, its script lost its methods (a failed build), or a C# reload happened since
# its last SetupImpl (IsInitialized() false).
func needs_setup() -> bool:
	return not is_instance_valid(impl) or not impl.has_method("IsInitialized") or not impl.IsInitialized()

# The live impl node, created (and parented under the plugin) when the old one is gone. An impl that is
# still valid is reused: its exported fields survive a C# reload and carry saved state into the next
# SetupImpl. Null when the script cannot be loaded or instanced yet (a failed build); try again next frame.
func ensure_impl() -> Node:
	if is_instance_valid(impl):
		return impl
	for child in _plugin.get_children():
		child.queue_free()
	impl = null
	var impl_class = load(_impl_path)
	if impl_class == null:
		return null
	impl = impl_class.new()
	if impl == null:
		return null
	_plugin.add_child(impl)
	return impl

func free_impl() -> void:
	if is_instance_valid(impl):
		impl.queue_free()
	impl = null
