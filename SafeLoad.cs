#nullable enable
using System.Collections.Generic;
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// Type-safe resource loading that survives C# assembly reloads, plus the folder walk every scanned
/// registry needs (folder-scanned content registries, editor tables over a folder).
///
/// Why not <c>GD.Load&lt;T&gt;</c>: that overload <em>throws</em> <see cref="System.InvalidCastException"/>
/// when the file comes back as a plain <see cref="Resource"/> with no script bound, and in the editor that
/// happens for reasons that have nothing to do with the file being wrong: most often a C# assembly
/// rebuild, after which resources already in the cache lose their script binding until something forces a
/// fresh load. So <see cref="Load{T}"/> pattern-matches instead of casting, re-binds with a cache-bypassing
/// load (<see cref="ResourceLoader.CacheMode.Replace"/>) when it sees that symptom, and skips (one log
/// line) a file that still will not bind. One bad file never takes out the rest of a folder.
/// </summary>
public static class SafeLoad
{
    /// <summary>What <see cref="Load{T}(string, out SafeLoad.Outcome, string, bool)"/> found.</summary>
    public enum Outcome
    {
        /// <summary>Loaded as the requested type.</summary>
        Loaded,
        /// <summary>Loaded as some other typed resource (a legitimate neighbour in a shared folder).</summary>
        OtherType,
        /// <summary>Failed to load, or loaded as a bare script-less <see cref="Resource"/> even after a
        /// re-binding load. Logged once.</summary>
        Unbound,
    }

    /// <summary>
    /// Loads <paramref name="path"/> as a <typeparamref name="T"/>, or null.
    ///  - Loaded as T: returned.
    ///  - Loaded as a bare, scriptless <see cref="Resource"/> (the lost-binding symptom above): loaded
    ///    again with <see cref="ResourceLoader.CacheMode.Replace"/> to re-bind; still bare = one log line
    ///    tagged <paramref name="label"/>, null.
    ///  - Loaded as some other type: null, silently — a scanned folder may hold other files.
    /// <paramref name="bForceReplace"/> always loads with Replace (re-reads the file into the cached
    /// instance in place): an editor tool wants that on every refresh, a runtime registry does not.
    /// </summary>
    public static T? Load<T>(string path, string label = "SafeLoad", bool bForceReplace = false) where T : Resource
        => Load<T>(path, out Outcome _, label, bForceReplace);

    /// <summary><see cref="Load{T}(string, string, bool)"/> that also says why it returned null, for callers that
    /// report problems (a content lint) instead of only logging them.</summary>
    public static T? Load<T>(string path, out Outcome outcome, string label = "SafeLoad", bool bForceReplace = false) where T : Resource
    {
        ResourceLoader.CacheMode mode = bForceReplace ? ResourceLoader.CacheMode.Replace : ResourceLoader.CacheMode.Reuse;
        Resource? loaded = ResourceLoader.Load(path, typeHint: null, mode);
        if (loaded is T typed)
        {
            outcome = Outcome.Loaded;
            return typed;
        }
        if (!IsUnbound(loaded))
        {
            outcome = Outcome.OtherType;
            if (IsEditorPlaceholder(loaded))
            {
                // A script without [Tool] runs as a placeholder in the editor: the instance is a plain
                // Resource, so it never matches T and every file would be skipped without a word.
                GD.PrintErr(
                    $"[{label}] skipped '{path}': its script ({loaded!.GetScript().As<Script>()?.ResourcePath}) is not a [Tool] script, " +
                    $"so the editor cannot instance it as {typeof(T).Name}. Add [Tool] to the resource class.");
            }
            return null;
        }
        if (!bForceReplace)
        {
            // CacheMode.Replace, not Reuse: a cached scriptless instance is exactly what we are trying to
            // get past, and reusing it would hand back the same broken object.
            loaded = ResourceLoader.Load(path, typeHint: null, ResourceLoader.CacheMode.Replace);
            if (loaded is T rebound)
            {
                outcome = Outcome.Loaded;
                return rebound;
            }
        }
        if (IsUnbound(loaded))
        {
            outcome = Outcome.Unbound;
            GD.PrintErr(
                $"[{label}] skipped '{path}': loaded as {loaded?.GetType().Name ?? "null"}, not {typeof(T).Name}. " +
                "If every file in this folder is skipped, restart the editor — a C# rebuild can leave cached resources without their script.");
        }
        else
        {
            outcome = Outcome.OtherType;
        }
        return null;
    }

    /// <summary>
    /// Load paths of every resource file in <paramref name="folder"/> (<c>.tres</c> / <c>.res</c>), in
    /// directory order. An exported build lists <c>X.tres.remap</c>: the load path is still
    /// <c>X.tres</c>, so the suffix is stripped. Hidden entries (a leading <c>.</c>) are skipped.
    /// <paramref name="bRecursive"/> also walks subfolders, each one where the listing meets it.
    /// A missing folder yields nothing; <paramref name="bReportMissing"/> logs it (with
    /// <paramref name="label"/>) — off for optional folders such as a mod's.
    /// </summary>
    public static List<string> Files(string folder, bool bRecursive, string label = "SafeLoad", bool bReportMissing = true)
    {
        List<string> found = new();
        HashSet<string> seen = new();
        Walk(EnsureSlash(folder), bRecursive, label, bReportMissing, found, seen);
        return found;
    }

    /// <summary><see cref="Files"/> then <see cref="Load{T}(string, string, bool)"/> on each: every T in the folder,
    /// skipping what fails to load or is another type.</summary>
    public static List<T> Folder<T>(string folder, bool bRecursive, string label = "SafeLoad", bool bForceReplace = false, bool bReportMissing = true) where T : Resource
    {
        List<T> result = new();
        foreach (string path in Files(folder, bRecursive, label, bReportMissing))
        {
            T? item = Load<T>(path, label, bForceReplace);
            if (item != null)
            {
                result.Add(item);
            }
        }
        return result;
    }

    /// <summary>"res://A" → "res://A/". Folder settings are typed by hand; both spellings work.</summary>
    public static string EnsureSlash(string folder) => folder.EndsWith("/") ? folder : folder + "/";

    /// <summary>Null (the file failed to load) or the plain Resource a C# script loses its binding to. Not a
    /// typed resource of another kind: those are legitimate neighbours, not errors.</summary>
    /// <summary>True for a resource whose script is attached but not running: in the editor, a C# script without
    /// <c>[Tool]</c> gets a placeholder instance, so the managed object is a plain <see cref="Resource"/>.</summary>
    public static bool IsEditorPlaceholder(Resource? loaded) => loaded != null && Engine.IsEditorHint()
        && loaded.GetType() == typeof(Resource) && loaded.GetScript().VariantType != Variant.Type.Nil;

    public static bool IsUnbound(Resource? loaded) => loaded == null || (loaded.GetType() == typeof(Resource) && loaded.GetScript().VariantType == Variant.Type.Nil);

    private static void Walk(string folder, bool bRecursive, string label, bool bReportMissing, List<string> found, HashSet<string> seen)
    {
        using DirAccess? dir = DirAccess.Open(folder);
        if (dir == null)
        {
            if (bReportMissing)
            {
                GD.PrintErr($"[{label}] folder not found: {folder}");
            }
            return;
        }

        dir.ListDirBegin();
        for (string name = dir.GetNext(); !string.IsNullOrEmpty(name); name = dir.GetNext())
        {
            if (name.StartsWith("."))
            {
                continue;
            }
            if (dir.CurrentIsDir())
            {
                if (bRecursive)
                {
                    Walk(folder + name + "/", bRecursive, label, bReportMissing, found, seen);
                }
                continue;
            }
            if (name.EndsWith(".remap"))
            {
                name = name.GetBaseName();
            }
            if (!name.EndsWith(".tres") && !name.EndsWith(".res"))
            {
                continue;
            }
            string path = folder + name;
            if (seen.Add(path))
            {
                found.Add(path);
            }
        }
        dir.ListDirEnd();
    }
}
