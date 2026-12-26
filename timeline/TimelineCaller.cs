#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// Finds the game code behind a <see cref="TimelineEntry"/>: the call stack without engine, .NET and Moonbreak plugin
/// frames. A game hides its own pass-through helpers with the standard <see cref="StackTraceHiddenAttribute"/>, so the
/// caller shown is the one that made the decision.
/// </summary>
internal static class TimelineCaller
{
    // Lambdas and local functions compile to names like <Open>b__12_0; keep the method they were written in.
    private static readonly Regex GeneratedName = new("<(?<method>[^>]+)>");

    private static string? _projectRoot;

    public static void Fill(TimelineEntry entry)
    {
        List<string> lines = new();
        foreach (StackFrame frame in new StackTrace(true).GetFrames())
        {
            MethodBase? method = frame.GetMethod();
            if (method == null || !IsGameCode(method))
            {
                continue;
            }
            string? file = frame.GetFileName();
            if (file == null)
            {
                // Source-generated glue has no useful location.
                continue;
            }
            if (file.EndsWith(".generated.cs", StringComparison.Ordinal))
            {
                continue;
            }
            int line = frame.GetFileLineNumber();
            if (lines.Count == 0)
            {
                entry.Caller = $"{Path.GetFileName(file)}:{line}";
            }
            lines.Add($"{Describe(method)}  {RelativeToProject(file)}:{line}");
        }
        entry.CallStack = string.Join('\n', lines);
    }

    private static bool IsGameCode(MethodBase method)
    {
        Type? type = method.DeclaringType;
        if (type == null)
        {
            return false;
        }
        string space = type.Namespace ?? "";
        if (IsInside(space, "Moonbreak") || IsInside(space, "Godot") || IsInside(space, "System"))
        {
            return false;
        }
        if (method.IsDefined(typeof(StackTraceHiddenAttribute), false))
        {
            return false;
        }
        // A lambda lives in a nested class, so look at the outer classes too.
        for (Type? outer = type; outer != null; outer = outer.DeclaringType)
        {
            if (outer.IsDefined(typeof(StackTraceHiddenAttribute), false))
            {
                return false;
            }
        }
        return true;
    }

    private static bool IsInside(string space, string root)
    {
        return space == root || space.StartsWith(root + ".", StringComparison.Ordinal);
    }

    private static string Describe(MethodBase method)
    {
        Type type = method.DeclaringType!;
        while (type.DeclaringType != null && type.Name.Contains('<'))
        {
            type = type.DeclaringType;
        }
        Match generated = GeneratedName.Match(method.Name);
        if (!generated.Success && method.DeclaringType != type)
        {
            // An async method or iterator: the name sits on the generated class instead.
            generated = GeneratedName.Match(method.DeclaringType!.Name);
        }
        string name = generated.Success ? generated.Groups["method"].Value : method.Name;
        return $"{type.Name}.{name}";
    }

    private static string RelativeToProject(string file)
    {
        _projectRoot ??= ProjectSettings.GlobalizePath("res://").Replace('\\', '/');
        string path = file.Replace('\\', '/');
        bool bInProject = _projectRoot.Length > 0 && path.StartsWith(_projectRoot, StringComparison.Ordinal);
        return bInProject ? path.Substring(_projectRoot.Length) : path;
    }
}
