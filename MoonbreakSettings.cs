#nullable enable
using System.Collections.Generic;
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// Reads (and, from C#, registers) <c>moonbreak/&lt;plugin&gt;/&lt;key&gt;</c> ProjectSettings with a fallback.
///
/// Why a fallback on every read: a plugin registers its settings from <c>plugin.gd</c> in the editor, so
/// <c>project.godot</c> only stores a key once someone changes it. An exported build, a headless test run or a
/// project that enabled the plugin before a key existed has no entry at all; the plugin's own default constant
/// must apply then. Each plugin keeps its key names and defaults; this class is only the plumbing.
/// </summary>
public static class MoonbreakSettings
{
    public static bool Has(string key) => ProjectSettings.HasSetting(key);

    /// <summary>The setting, or <paramref name="fallback"/> when the key is missing. An empty string that is
    /// set is returned as is (use <see cref="GetStringOr"/> to treat empty as unset).</summary>
    public static string GetString(string key, string fallback = "") => ProjectSettings.HasSetting(key) ? ProjectSettings.GetSetting(key).AsString() : fallback;

    /// <summary>The setting, or <paramref name="fallback"/> when the key is missing <em>or empty</em>.</summary>
    public static string GetStringOr(string key, string fallback)
    {
        string value = GetString(key, "");
        return string.IsNullOrEmpty(value) ? fallback : value;
    }

    public static bool GetBool(string key, bool fallback) => ProjectSettings.HasSetting(key) ? ProjectSettings.GetSetting(key).AsBool() : fallback;

    public static int GetInt(string key, int fallback) => ProjectSettings.HasSetting(key) ? ProjectSettings.GetSetting(key).AsInt32() : fallback;

    public static float GetFloat(string key, float fallback) => ProjectSettings.HasSetting(key) ? ProjectSettings.GetSetting(key).AsSingle() : fallback;

    /// <summary>A string-list setting (<c>PackedStringArray</c>), entries trimmed and blank ones dropped.
    /// Missing key = empty list.</summary>
    public static List<string> GetStringList(string key)
    {
        List<string> list = new();
        if (!ProjectSettings.HasSetting(key))
        {
            return list;
        }
        foreach (string entry in ProjectSettings.GetSetting(key).AsStringArray())
        {
            if (!string.IsNullOrWhiteSpace(entry))
            {
                list.Add(entry.Trim());
            }
        }
        return list;
    }

    /// <summary>Loads the resource a path setting names. Null when the setting is missing or empty, or (with
    /// one warning tagged <paramref name="logTag"/>) when the file is gone.</summary>
    public static T? LoadResource<T>(string key, string logTag) where T : Resource
    {
        string path = GetString(key);
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }
        if (!ResourceLoader.Exists(path))
        {
            GD.PushWarning($"[{logTag}] {key} points at a missing resource: {path}");
            return null;
        }
        return GD.Load<T>(path);
    }

    /// <summary>
    /// Registers a setting so it shows in Project Settings with a type and hint: written only when missing,
    /// with <paramref name="defaultValue"/> as its initial value (so <c>project.godot</c> stores it only once
    /// it differs). Same steps as <c>settings.gd</c>'s <c>register</c>, for C# editor code; call it from
    /// editor code only (an exported build has no use for property info).
    /// </summary>
    public static void Register(string key, Variant defaultValue, PropertyHint hint = PropertyHint.None, string hintString = "", bool bBasic = false)
    {
        if (!ProjectSettings.HasSetting(key))
        {
            ProjectSettings.SetSetting(key, defaultValue);
        }
        ProjectSettings.SetInitialValue(key, defaultValue);
        if (bBasic)
        {
            ProjectSettings.SetAsBasic(key, true);
        }
        Godot.Collections.Dictionary info = new()
        {
            { "name", key },
            { "type", (int)defaultValue.VariantType },
            { "hint", (int)hint },
            { "hint_string", hintString },
        };
        ProjectSettings.AddPropertyInfo(info);
    }
}
