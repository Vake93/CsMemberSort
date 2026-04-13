using CSharpier.Core;
using CSharpier.Core.CSharp;
using Microsoft.CodeAnalysis.CSharp;

namespace DotnetFormatSort;

/// <summary>
/// High-level API: parse a C# source string, apply the member-sort rewriter,
/// optionally run CSharpier formatting, and return the result.
/// </summary>
public static class Sorter
{
    private static readonly CodeFormatterOptions DefaultOptions = new();

    public static string Sort(string source, bool runCsharpier = false)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var root = tree.GetRoot();
        var rewriter = new MemberSortRewriter();
        var newRoot = rewriter.Visit(root);
        var sorted = newRoot.ToFullString();

        if (!runCsharpier)
            return sorted;

        var result = CSharpFormatter.Format(sorted, DefaultOptions);
        // If CSharpier encountered compilation errors it returns the input unchanged.
        return result.CompilationErrors.Any() ? sorted : result.Code;
    }

    public static async Task<string> SortAsync(
        string source,
        bool runCsharpier = false,
        CancellationToken cancellationToken = default
    )
    {
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var root = await tree.GetRootAsync(cancellationToken);
        var rewriter = new MemberSortRewriter();
        var newRoot = rewriter.Visit(root);
        var sorted = newRoot.ToFullString();

        if (!runCsharpier)
            return sorted;

        var result = await CSharpFormatter.FormatAsync(sorted, DefaultOptions, cancellationToken);
        return result.CompilationErrors.Any() ? sorted : result.Code;
    }
}
