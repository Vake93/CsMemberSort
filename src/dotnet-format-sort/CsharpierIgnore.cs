using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace DotnetFormatSort;

/// <summary>
/// Reads a <c>.csharpierignore</c> file and exposes a method to test whether
/// a given file path should be excluded from formatting.
///
/// Syntax mirrors .gitignore:
/// - Lines starting with <c>#</c> are comments.
/// - Blank lines are ignored.
/// - A trailing <c>/</c> means the pattern matches only directories (and their contents).
/// - Patterns without a leading <c>/</c> are matched against any path segment.
/// - Leading <c>/</c> anchors the pattern to the directory containing the ignore file.
/// - <c>*</c> matches any characters except <c>/</c>; <c>**</c> matches across directories.
/// </summary>
public sealed class CsharpierIgnore
{
    // On Windows paths are case-insensitive; honour that in all comparisons.
    private static readonly StringComparison PathComparison = RuntimeInformation.IsOSPlatform(
        OSPlatform.Windows
    )
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    private static readonly RegexOptions PatternRegexOptions = RuntimeInformation.IsOSPlatform(
        OSPlatform.Windows
    )
        ? RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        : RegexOptions.None;

    private readonly string _root;
    private readonly IReadOnlyList<string> _patterns;

    private CsharpierIgnore(string root, IReadOnlyList<string> patterns)
    {
        _root = root;
        _patterns = patterns;
    }

    /// <summary>
    /// Loads the <c>.csharpierignore</c> nearest to <paramref name="startDirectory"/>
    /// by walking up the directory tree.  Returns an empty instance if none is found.
    /// </summary>
    public static CsharpierIgnore Load(string startDirectory)
    {
        var dir = new DirectoryInfo(startDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, ".csharpierignore");
            if (File.Exists(candidate))
            {
                var lines = File.ReadAllLines(candidate)
                    .Where(l => !string.IsNullOrWhiteSpace(l) && !l.TrimStart().StartsWith('#'))
                    .Select(l => l.TrimEnd())
                    .ToList();
                return new CsharpierIgnore(dir.FullName, lines);
            }
            dir = dir.Parent;
        }
        return new CsharpierIgnore(startDirectory, []);
    }

    /// <summary>Returns <c>true</c> if the file should be ignored.</summary>
    public bool IsIgnored(string absoluteFilePath)
    {
        if (_patterns.Count == 0)
            return false;

        // Work with a normalised relative path (forward slashes).
        var relative = Path.GetRelativePath(_root, absoluteFilePath).Replace('\\', '/');

        foreach (var rawPattern in _patterns)
        {
            if (Matches(relative, rawPattern))
                return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Pattern matching
    // ------------------------------------------------------------------

    private static bool Matches(string relativePath, string pattern)
    {
        // Directory pattern: ends with '/' → match anything inside that directory.
        if (pattern.EndsWith('/'))
        {
            var dirPattern = pattern.TrimEnd('/');
            // anchored (has a slash in the middle or starts with one after trim)
            if (dirPattern.Contains('/'))
            {
                dirPattern = dirPattern.TrimStart('/');
                return relativePath.StartsWith(dirPattern + '/', PathComparison)
                    || GlobMatch(relativePath, dirPattern + "/**", PathComparison);
            }
            // unanchored – match the directory name anywhere in the path
            return relativePath.StartsWith(dirPattern + '/', PathComparison)
                || relativePath.Contains('/' + dirPattern + '/', StringComparison.Ordinal);
        }

        // Anchored pattern: starts with '/' (relative to root).
        if (pattern.StartsWith('/'))
        {
            var anchored = pattern.TrimStart('/');
            return string.Equals(relativePath, anchored, PathComparison)
                || relativePath.StartsWith(anchored + '/', PathComparison)
                || GlobMatch(relativePath, anchored, PathComparison);
        }

        // If the pattern contains a '/' (but not just trailing), treat as a path relative to root.
        if (pattern.Contains('/'))
        {
            return string.Equals(relativePath, pattern, PathComparison)
                || relativePath.StartsWith(pattern + '/', PathComparison)
                || GlobMatch(relativePath, pattern, PathComparison);
        }

        // Simple filename or segment — matches any component and supports wildcards.
        var fileName = Path.GetFileName(relativePath);
        return string.Equals(fileName, pattern, PathComparison)
            || string.Equals(relativePath, pattern, PathComparison)
            || GlobMatch(fileName, pattern, PathComparison)
            || GlobMatch(relativePath, "**/" + pattern, PathComparison);
    }

    /// <summary>
    /// Converts a glob pattern (supporting <c>*</c>, <c>**</c>, <c>?</c>) to a
    /// <see cref="Regex"/> and tests it against <paramref name="path"/>.
    /// </summary>
    private static bool GlobMatch(string path, string glob, StringComparison comparison)
    {
        // Only do the expensive regex path if the glob contains wildcards.
        if (!glob.Contains('*') && !glob.Contains('?'))
            return false;

        var regexOptions =
            comparison == StringComparison.OrdinalIgnoreCase
                ? PatternRegexOptions | RegexOptions.IgnoreCase
                : PatternRegexOptions;

        // Build regex: escape everything, then unescape our glob tokens.
        var regexStr =
            "^"
            + Regex
                .Escape(glob)
                .Replace(@"\*\*", "§STARSTAR§") // placeholder
                .Replace(@"\*", "[^/]*")
                .Replace(@"\?", "[^/]")
                .Replace("§STARSTAR§", ".*") // ** matches across directory separators
            + "$";

        try
        {
            return Regex.IsMatch(path, regexStr, regexOptions);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
