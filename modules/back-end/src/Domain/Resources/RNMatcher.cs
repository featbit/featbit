using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Domain.Resources;

public static class RNMatcher
{
    private static readonly ConcurrentDictionary<string, Regex> RegexCache = new();

    // Tags in a segment are alternatives. Keep the rest of the scope intact
    // so different Allow statements can cover different tags on the same path.
    internal static IEnumerable<string> TagAlternatives(string pattern)
    {
        if (pattern.Contains(','))
        {
            var segments = pattern.Split(':', 16);
            for (var i = 0; i < segments.Length; i++)
            {
                var parts = segments[i].Split(';', 3);
                if (parts.Length != 2 || !parts[1].Contains(','))
                {
                    continue;
                }

                // Split one level only to avoid expanding a cross product of tag lists.
                foreach (var tag in parts[1].Split(',', 16))
                {
                    segments[i] = $"{parts[0]};{tag}";
                    yield return string.Join(':', segments);
                }

                yield break;
            }
        }

        yield return pattern;
    }

    // Compare patterns using the same segment and tag limits as IsMatch.
    public static bool Covers(string parent, string child)
    {
        var scope = parent.Split(':', 16);
        var requested = child.Split(':', 16);
        if (scope.Length > requested.Length)
        {
            return false;
        }

        for (var i = 0; i < scope.Length; i++)
        {
            var from = scope[i].Split(';', 3);
            var to = requested[i].Split(';', 3);
            if (!WildcardCovers(from[0], to[0]))
            {
                return false;
            }

            if (from.Length > 1 && from[1].Length > 0)
            {
                var tags = from[1].Split(',', 16);
                if (to.Length < 2 || to[1].Length == 0 ||
                    !to[1].Split(',', 16).All(tag => tags.Any(pattern => WildcardCovers(pattern, tag))))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool WildcardCovers(string parent, string child)
    {
        if (parent == child)
        {
            return true;
        }

        if (!child.Contains('*'))
        {
            return MatchesWildcard(parent, child);
        }

        // Only infer containment for a single wildcard with fixed ends.
        var star = parent.IndexOf('*');
        return star >= 0 && star == parent.LastIndexOf('*') &&
               child.StartsWith(parent[..star], StringComparison.Ordinal) &&
               child.EndsWith(parent[(star + 1)..], StringComparison.Ordinal);
    }

    public static bool MayOverlap(string left, string right)
    {
        if (left.Contains('\n') || right.Contains('\n'))
        {
            return true;
        }

        // Different tags can coexist on the same resource. Only paths can rule out overlap.
        var a = left.Split(':', 16);
        var b = right.Split(':', 16);
        for (var i = 0; i < Math.Min(a.Length, b.Length); i++)
        {
            var x = a[i].Split(';', 2)[0];
            var y = b[i].Split(';', 2)[0];
            if (!PathsMayOverlap(x, y))
            {
                return false;
            }
        }

        return true;
    }

    private static bool PathsMayOverlap(string left, string right)
    {
        if (!left.Contains('*'))
        {
            return MatchesWildcard(right, left);
        }

        if (!right.Contains('*'))
        {
            return MatchesWildcard(left, right);
        }

        // Only rule out overlap when the fixed ends conflict.
        var x = left.Split('*');
        var y = right.Split('*');
        return (x[0].StartsWith(y[0], StringComparison.Ordinal) || y[0].StartsWith(x[0], StringComparison.Ordinal)) &&
               (x[^1].EndsWith(y[^1], StringComparison.Ordinal) || y[^1].EndsWith(x[^1], StringComparison.Ordinal));
    }

    public static bool IsMatch(string resource, string pattern)
    {
        var resourceSpan = resource.AsSpan();
        var patternSpan = pattern.AsSpan();

        if (resourceSpan.Length == 0 || patternSpan.Length == 0)
        {
            // empty resource or pattern doesn't match anything (not even empty)
            return false;
        }

        // Stack-allocate Range arrays; 16 segments / 16 tags per segment is far beyond any real RN.
        Span<Range> resourceSegmentRanges = stackalloc Range[16];
        Span<Range> patternSegmentRanges = stackalloc Range[16];

        var resourceSegmentCount = resourceSpan.Split(resourceSegmentRanges, ':');
        var patternSegmentCount = patternSpan.Split(patternSegmentRanges, ':');

        if (patternSegmentCount > resourceSegmentCount)
        {
            // if pattern has more segments than resource, it can't match
            // e.g. "project/foo" doesn't match "project/foo:env/prod"
            return false;
        }

        // Reused across loop iterations; Split overwrites them each time.
        Span<Range> resourceParts = stackalloc Range[4]; // [0]=path, [1]=tags chunk
        Span<Range> patternParts = stackalloc Range[4];
        Span<Range> resourceTagRanges = stackalloc Range[16];
        Span<Range> patternTagRanges = stackalloc Range[16];

        for (var i = 0; i < patternSegmentCount; i++)
        {
            // segment example: "project/foo;tagA,tagB"
            var resourceSegment = resourceSpan[resourceSegmentRanges[i]];
            var patternSegment = patternSpan[patternSegmentRanges[i]];

            var resourcePartCount = resourceSegment.Split(resourceParts, ';');
            var patternPartCount = patternSegment.Split(patternParts, ';');

            // match path (check if pattern path matches resource path)
            var resourcePath = resourceSegment[resourceParts[0]];
            var patternPath = patternSegment[patternParts[0]];
            if (!MatchesWildcard(patternPath, resourcePath))
            {
                return false;
            }

            // if pattern doesn't have tags; no need to check resource for tags
            if (patternPartCount <= 1)
            {
                continue;
            }

            // match tag (check if any pattern tag matches any resource tag)
            var patternTagsPart = patternSegment[patternParts[1]];
            if (patternTagsPart.Length > 0)
            {
                // pattern has tags but resource doesn't → no match (e.g. "project/foo;tagA" doesn't match "project/foo")
                var resourceTagsPart = resourceSegment[resourceParts[1]];
                if (resourcePartCount <= 1 || resourceTagsPart.Length == 0)
                {
                    return false;
                }

                var patternTagCount = patternTagsPart.Split(patternTagRanges, ',');
                var resourceTagCount = resourceTagsPart.Split(resourceTagRanges, ',');

                var hit = false;
                for (var pt = 0; pt < patternTagCount && !hit; pt++)
                {
                    var patternTag = patternTagsPart[patternTagRanges[pt]];
                    for (var t = 0; t < resourceTagCount; t++)
                    {
                        if (MatchesWildcard(patternTag, resourceTagsPart[resourceTagRanges[t]]))
                        {
                            hit = true;
                            break;
                        }
                    }
                }

                if (!hit)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Returns true if <paramref name="value"/> matches the wildcard <paramref name="pattern"/>.
    /// Uses a zero-allocation span comparison fast-path when the pattern contains no wildcards,
    /// otherwise falls back to a compiled, cached <see cref="Regex"/>.
    /// </summary>
    private static bool MatchesWildcard(ReadOnlySpan<char> pattern, ReadOnlySpan<char> value)
    {
        if (!pattern.Contains('*'))
        {
            return pattern.SequenceEqual(value);
        }

        var patternString = pattern.ToString();
        var regex = RegexCache.GetOrAdd(patternString, BuildRegex);
        return regex.IsMatch(value);
    }

    private static Regex BuildRegex(string wildcardPattern)
    {
        // for example, "foo*bar" becomes "^foo.*bar$"
        var regexPattern =
            "^" +
            string.Join(".*", wildcardPattern.Split('*').Select(Regex.Escape)) +
            "$";

        return new Regex(regexPattern, RegexOptions.Compiled);
    }
}
