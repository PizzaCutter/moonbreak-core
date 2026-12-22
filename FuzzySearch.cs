#nullable enable
using System;
using System.Collections.Generic;

namespace Moonbreak.Core;

/// <summary>
/// The fuzzy matcher behind every Moonbreak search box (console commands, Tuning tables, map-tool tiles).
/// One rule, so the same query ranks the same way everywhere: a case-insensitive substring hit beats any
/// in-order subsequence, and an earlier substring beats a later one.
/// </summary>
public static class FuzzySearch
{
    /// <summary>Higher = better match; -1 = no match; 0 for an empty query (everything matches equally).
    /// A substring hit scores <c>1000 - index</c>; an in-order subsequence scores the number of matched
    /// characters (always below any substring hit for realistic lengths).</summary>
    public static int Score(string query, string candidate)
    {
        if (string.IsNullOrEmpty(query)) { return 0; }

        string queryLower = query.ToLowerInvariant();
        string candidateLower = candidate.ToLowerInvariant();

        int subIndex = candidateLower.IndexOf(queryLower, StringComparison.Ordinal);
        if (subIndex >= 0) { return 1000 - subIndex; }

        int queryIndex = 0;
        int score = 0;
        for (int ci = 0; ci < candidateLower.Length && queryIndex < queryLower.Length; ci++)
        {
            if (candidateLower[ci] == queryLower[queryIndex]) { score++; queryIndex++; }
        }

        if (queryIndex < queryLower.Length) { return -1; }
        return score;
    }

    /// <summary>Indices in <paramref name="candidate"/> that <see cref="Score"/> matched (for highlighting),
    /// or null when it does not match. An empty query matches with no positions.</summary>
    public static HashSet<int>? GetMatchPositions(string query, string candidate)
    {
        if (string.IsNullOrEmpty(query)) { return new HashSet<int>(); }

        string queryLower = query.ToLowerInvariant();
        string candidateLower = candidate.ToLowerInvariant();

        int subIndex = candidateLower.IndexOf(queryLower, StringComparison.Ordinal);
        if (subIndex >= 0)
        {
            HashSet<int> sub = new();
            for (int i = subIndex; i < subIndex + queryLower.Length; i++) { sub.Add(i); }
            return sub;
        }

        int queryIndex = 0;
        HashSet<int> fuzzy = new();
        for (int ci = 0; ci < candidateLower.Length && queryIndex < queryLower.Length; ci++)
        {
            if (candidateLower[ci] == queryLower[queryIndex]) { fuzzy.Add(ci); queryIndex++; }
        }

        if (queryIndex < queryLower.Length) { return null; }
        return fuzzy;
    }
}
