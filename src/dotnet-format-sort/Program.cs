using System.CommandLine;
using DotnetFormatSort;

// ---------------------------------------------------------------------------
// Root command
// ---------------------------------------------------------------------------

var pathsArgument = new Argument<string[]>(
    name: "paths",
    description: "One or more file paths, glob patterns, or directories to process."
)
{
    Arity = ArgumentArity.OneOrMore,
};

var dryRunOption = new Option<bool>(
    aliases: ["--dry-run", "-d"],
    description: "Print a unified diff for each file that would change and exit with code 1 if any changes are needed."
);

var backupOption = new Option<bool>(
    aliases: ["--backup", "-b"],
    description: "Write a .bak copy of each file before overwriting it."
);

var verifyOption = new Option<bool>(
    aliases: ["--verify"],
    description: "Like --dry-run but silent: exit code 1 if any file would change, 0 otherwise."
);

var noRecurseOption = new Option<bool>(
    aliases: ["--no-recurse"],
    description: "Do not recurse into sub-directories when a directory is given."
);

var noFormatOption = new Option<bool>(
    aliases: ["--no-format"],
    description: "Skip CSharpier formatting after sorting (formatting is on by default)."
);

var rootCommand = new RootCommand(
    "Reformat C# source files so that class members appear in canonical order."
)
{
    pathsArgument,
    dryRunOption,
    backupOption,
    verifyOption,
    noRecurseOption,
    noFormatOption,
};

rootCommand.SetHandler(ctx =>
{
    var paths = ctx.ParseResult.GetValueForArgument(pathsArgument);
    var dryRun = ctx.ParseResult.GetValueForOption(dryRunOption);
    var backup = ctx.ParseResult.GetValueForOption(backupOption);
    var verify = ctx.ParseResult.GetValueForOption(verifyOption);
    var noRecurse = ctx.ParseResult.GetValueForOption(noRecurseOption);
    var noFormat = ctx.ParseResult.GetValueForOption(noFormatOption);

    // Load .csharpierignore anchored to the working directory.
    var csharpierIgnore = CsharpierIgnore.Load(Directory.GetCurrentDirectory());

    var files = ResolveFiles(paths, noRecurse);
    var exitCode = ProcessFiles(files, dryRun, backup, verify, !noFormat, csharpierIgnore);
    ctx.ExitCode = exitCode;
});

return await rootCommand.InvokeAsync(args);

// ---------------------------------------------------------------------------
// File resolution
// ---------------------------------------------------------------------------

static IEnumerable<string> ResolveFiles(IEnumerable<string> paths, bool noRecurse)
{
    var searchOption = noRecurse ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories;
    // Deduplicate so overlapping inputs (e.g. a directory + a file inside it) don't process
    // the same file twice.
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var path in paths)
    {
        if (Directory.Exists(path))
        {
            foreach (var f in Directory.EnumerateFiles(path, "*.cs", searchOption))
            {
                if (seen.Add(Path.GetFullPath(f)))
                    yield return f;
            }
        }
        else if (File.Exists(path))
        {
            if (seen.Add(Path.GetFullPath(path)))
                yield return path;
        }
        else
        {
            // Treat as a glob pattern
            var directory = Path.GetDirectoryName(path) ?? ".";
            var pattern = Path.GetFileName(path);
            if (!Directory.Exists(directory))
            {
                Console.Error.WriteLine($"warning: path not found: {path}");
                continue;
            }
            foreach (var f in Directory.EnumerateFiles(directory, pattern, searchOption))
            {
                if (seen.Add(Path.GetFullPath(f)))
                    yield return f;
            }
        }
    }
}

// ---------------------------------------------------------------------------
// File processing
// ---------------------------------------------------------------------------

static int ProcessFiles(
    IEnumerable<string> files,
    bool dryRun,
    bool backup,
    bool verify,
    bool runCsharpier,
    CsharpierIgnore csharpierIgnore
)
{
    var anyChanges = false;

    foreach (var file in files)
    {
        var absolutePath = Path.GetFullPath(file);
        var formatThisFile = runCsharpier && !csharpierIgnore.IsIgnored(absolutePath);

        string original;
        System.Text.Encoding fileEncoding;
        try
        {
            // Detect encoding (BOM-aware) so we write back with the same encoding.
            using var reader = new StreamReader(file, detectEncodingFromByteOrderMarks: true);
            original = reader.ReadToEnd();
            fileEncoding = reader.CurrentEncoding;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error reading {file}: {ex.Message}");
            continue;
        }

        string sorted;
        try
        {
            sorted = Sorter.Sort(original, runCsharpier: formatThisFile);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error processing {file}: {ex.Message}");
            continue;
        }

        if (sorted == original)
            continue;

        anyChanges = true;

        if (verify)
        {
            // Silent – just note that this file needs changes.
            continue;
        }

        if (dryRun)
        {
            Console.WriteLine(UnifiedDiff(file, original, sorted));
            continue;
        }

        // Write changes
        if (backup)
        {
            try
            {
                File.Copy(file, file + ".bak", overwrite: true);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"error writing backup for {file}: {ex.Message}");
            }
        }

        try
        {
            File.WriteAllText(file, sorted, fileEncoding);
            Console.WriteLine($"sorted: {file}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error writing {file}: {ex.Message}");
        }
    }

    // --dry-run and --verify return 1 when changes are needed (useful for CI).
    // Normal write mode always returns 0.
    if (dryRun || verify)
        return anyChanges ? 1 : 0;
    return 0;
}

// ---------------------------------------------------------------------------
// Minimal unified diff
// ---------------------------------------------------------------------------

static string UnifiedDiff(string filePath, string original, string updated)
{
    var originalLines = original.Split('\n');
    var updatedLines = updated.Split('\n');

    var sb = new System.Text.StringBuilder();
    sb.AppendLine($"--- {filePath}");
    sb.AppendLine($"+++ {filePath}");

    // Very simple line-based diff: show all lines with +/- markers.
    // A proper Myers diff is beyond the scope of this tool; this gives a
    // readable indication of what changed.
    var maxLen = Math.Max(originalLines.Length, updatedLines.Length);
    for (var i = 0; i < maxLen; i++)
    {
        var origLine = i < originalLines.Length ? originalLines[i] : null;
        var newLine = i < updatedLines.Length ? updatedLines[i] : null;

        if (origLine == newLine)
        {
            sb.AppendLine($" {origLine}");
        }
        else
        {
            if (origLine is not null)
                sb.AppendLine($"-{origLine}");
            if (newLine is not null)
                sb.AppendLine($"+{newLine}");
        }
    }

    return sb.ToString();
}
