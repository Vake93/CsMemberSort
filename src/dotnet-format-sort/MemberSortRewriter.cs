using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DotnetFormatSort;

/// <summary>
/// Rewrites a C# syntax tree so that members within each type declaration
/// appear in canonical order as defined by <see cref="MemberCategory"/>.
///
/// Trivia (blank lines, XML doc comments, inline comments, preprocessor
/// directives) is preserved by transferring leading trivia carefully when
/// members are reordered.  <c>#region</c>/<c>#endregion</c> blocks are
/// treated as atomic units sorted by the category of their first member.
/// </summary>
public class MemberSortRewriter : CSharpSyntaxRewriter
{
    // ------------------------------------------------------------------
    // CSharpSyntaxRewriter overrides – visit each type container
    // ------------------------------------------------------------------

    public override SyntaxNode VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        node = (ClassDeclarationSyntax)base.VisitClassDeclaration(node)!;
        return node.WithMembers(SortMembers(node.Members));
    }

    public override SyntaxNode VisitStructDeclaration(StructDeclarationSyntax node)
    {
        node = (StructDeclarationSyntax)base.VisitStructDeclaration(node)!;
        return node.WithMembers(SortMembers(node.Members));
    }

    public override SyntaxNode VisitRecordDeclaration(RecordDeclarationSyntax node)
    {
        node = (RecordDeclarationSyntax)base.VisitRecordDeclaration(node)!;
        return node.WithMembers(SortMembers(node.Members));
    }

    // ------------------------------------------------------------------
    // Core sorting logic
    // ------------------------------------------------------------------

    private static SyntaxList<MemberDeclarationSyntax> SortMembers(
        SyntaxList<MemberDeclarationSyntax> members
    )
    {
        if (members.Count <= 1)
            return members;

        // Group members into "atoms": either a single member or a #region block.
        var originalAtoms = BuildAtoms(members);

        // Stable-sort atoms by (category, accessRank, isInstance, originalIndex).
        var sorted = originalAtoms
            .Select((a, i) => (atom: a, index: i))
            .OrderBy(t => t.atom.Category)
            .ThenBy(t => t.atom.SecondaryKey.AccessRank)
            .ThenBy(t => t.atom.SecondaryKey.IsInstance)
            .ThenBy(t => t.index) // stable: preserve relative order within same bucket
            .Select(t => t.atom)
            .ToList();

        // If nothing moved, return the original list (idempotency short-circuit).
        var changed = false;
        for (var i = 0; i < originalAtoms.Count; i++)
        {
            if (!ReferenceEquals(originalAtoms[i], sorted[i]))
            {
                changed = true;
                break;
            }
        }
        return !changed
            ? members
            :
            // Reconstruct the flattened member list, re-attaching leading trivia.
            ReattachTrivia(sorted, originalAtoms);
    }

    // ------------------------------------------------------------------
    // Trivia reattachment
    // ------------------------------------------------------------------

    /// <summary>
    /// Rebuilds a flat SyntaxList with trivia correctly assigned.
    ///
    /// Strategy (per atom slot):
    /// - The "structural preamble" (leading end-of-line + whitespace trivia before any
    ///   meaningful trivia such as doc comments or #region) is POSITIONAL — it stays
    ///   attached to the slot, so blank lines between members don't move.
    /// - The "semantic trivia" (doc comments, regular comments, preprocessor directives)
    ///   is MEMBER-ATTACHED — it travels with the member so doc comments stay correct.
    ///
    /// For multi-member region atoms, only the first member's preamble is replaced;
    /// interior members keep their original trivia.
    /// </summary>
    private static SyntaxList<MemberDeclarationSyntax> ReattachTrivia(
        List<MemberAtom> sorted,
        List<MemberAtom> originalAtoms
    )
    {
        // Preamble for each atom slot = whitespace-only prefix of the first member in that slot.
        var slotPreambles = originalAtoms
            .Select(a => ExtractPreamble(a.Members[0].GetLeadingTrivia()))
            .ToList();

        var result = new List<MemberDeclarationSyntax>();

        for (var atomIdx = 0; atomIdx < sorted.Count; atomIdx++)
        {
            var atom = sorted[atomIdx];
            var preamble = slotPreambles[atomIdx];

            var firstInAtom = true;
            foreach (var member in atom.Members)
            {
                if (firstInAtom)
                {
                    // Replace only the structural preamble; keep the member's own semantic trivia.
                    var semanticTrivia = ExtractSemanticTrivia(member.GetLeadingTrivia());
                    result.Add(member.WithLeadingTrivia(preamble.AddRange(semanticTrivia)));
                    firstInAtom = false;
                }
                else
                {
                    // Interior members of a region atom — keep their trivia as-is.
                    result.Add(member);
                }
            }
        }

        return SyntaxFactory.List(result);
    }

    /// <summary>
    /// Returns the leading whitespace-only prefix trivia (end-of-line and whitespace nodes)
    /// that appear before any "significant" trivia such as doc comments, comments, or directives.
    /// </summary>
    private static SyntaxTriviaList ExtractPreamble(SyntaxTriviaList trivia)
    {
        var preamble = new List<SyntaxTrivia>();
        foreach (var t in trivia)
        {
            if (t.IsKind(SyntaxKind.WhitespaceTrivia) || t.IsKind(SyntaxKind.EndOfLineTrivia))
                preamble.Add(t);
            else
                break;
        }
        return SyntaxFactory.TriviaList(preamble);
    }

    /// <summary>
    /// Returns all trivia starting from the first "significant" (non-whitespace, non-EOL) node.
    /// </summary>
    private static SyntaxTriviaList ExtractSemanticTrivia(SyntaxTriviaList trivia)
    {
        var semantic = new List<SyntaxTrivia>();
        var foundSignificant = false;
        foreach (var t in trivia)
        {
            if (!foundSignificant)
            {
                if (t.IsKind(SyntaxKind.WhitespaceTrivia) || t.IsKind(SyntaxKind.EndOfLineTrivia))
                    continue;
                foundSignificant = true;
            }
            semantic.Add(t);
        }
        return SyntaxFactory.TriviaList(semantic);
    }

    // ------------------------------------------------------------------
    // Atom building (#region support)
    // ------------------------------------------------------------------

    /// <summary>
    /// Partitions the flat member list into atoms.  A <c>#region</c> block
    /// is an atom whose members span from the member that has the
    /// <c>#region</c> directive in its leading trivia up to and including
    /// the member whose trailing trivia (or the next member's leading trivia)
    /// contains the matching <c>#endregion</c>.
    /// </summary>
    private static List<MemberAtom> BuildAtoms(SyntaxList<MemberDeclarationSyntax> members)
    {
        var atoms = new List<MemberAtom>();
        var i = 0;
        while (i < members.Count)
        {
            var member = members[i];

            if (StartsRegion(member))
            {
                // Collect all members until we see the matching #endregion
                var regionMembers = new List<MemberDeclarationSyntax> { member };
                var depth = CountRegionStarts(member) - CountRegionEnds(member);
                i++;
                while (i < members.Count && depth > 0)
                {
                    var m = members[i];
                    regionMembers.Add(m);
                    depth += CountRegionStarts(m) - CountRegionEnds(m);
                    i++;
                }
                // If #endregion ended up in the trailing trivia of the previous member,
                // we may have consumed it already; either way treat the collected list as one atom.
                atoms.Add(new MemberAtom(regionMembers));
            }
            else
            {
                atoms.Add(new MemberAtom(new List<MemberDeclarationSyntax> { member }));
                i++;
            }
        }
        return atoms;
    }

    private static bool StartsRegion(MemberDeclarationSyntax member) =>
        CountRegionStarts(member) > 0;

    private static int CountRegionStarts(MemberDeclarationSyntax member) =>
        member.GetLeadingTrivia().Count(t => t.IsKind(SyntaxKind.RegionDirectiveTrivia));

    private static int CountRegionEnds(MemberDeclarationSyntax member)
    {
        var count = 0;
        count += member
            .GetLeadingTrivia()
            .Count(t => t.IsKind(SyntaxKind.EndRegionDirectiveTrivia));
        count += member
            .GetTrailingTrivia()
            .Count(t => t.IsKind(SyntaxKind.EndRegionDirectiveTrivia));
        // Also check any interior trivia of child tokens (e.g. closing brace trivia)
        foreach (var token in member.DescendantTokens())
        {
            if (token == member.GetFirstToken())
                continue; // already counted leading
            count += token.LeadingTrivia.Count(t => t.IsKind(SyntaxKind.EndRegionDirectiveTrivia));
        }
        return count;
    }

    // ------------------------------------------------------------------
    // Nested helper: MemberAtom
    // ------------------------------------------------------------------

    /// <summary>
    /// An atom is either a single member or a #region block treated as one unit.
    /// Its sort key is derived from its first member.
    /// </summary>
    private sealed class MemberAtom
    {
        public MemberAtom(IReadOnlyList<MemberDeclarationSyntax> members)
        {
            Members = members;
            var first = members[0];
            Category = MemberClassifier.GetCategory(first);
            SecondaryKey = MemberClassifier.GetSecondaryKey(first);
        }

        public IReadOnlyList<MemberDeclarationSyntax> Members { get; }
        public MemberCategory Category { get; }

        public (int AccessRank, int IsInstance) SecondaryKey { get; }
    }
}
