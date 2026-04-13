# dotnet-format-sort

A .NET 10 CLI tool (`dotnet format-sort`) that rewrites C# source files into canonical member order using the Roslyn SDK, with optional CSharpier post-formatting.

## Build & Test

```bash
dotnet build                  # build solution
dotnet test                   # run all xUnit tests
./install.sh                  # pack → uninstall old → install globally
```

Run the tool locally without installing:
```bash
dotnet run --project src/dotnet-format-sort -- <paths> [--dry-run] [--verify] [--backup] [--no-recurse] [--no-format]
```

- `--dry-run` / `--verify` exit `1` if changes are needed (CI use). Normal write mode always exits `0`.
- CSharpier formatting runs **by default**. Pass `--no-format` to skip it. Files matched by `.csharpierignore` are automatically excluded.

## Architecture

```
Program.cs          CLI, file I/O, CsharpierIgnore loading
  └─ Sorter.cs      Public API: Sort(source, runCsharpier)
       └─ MemberSortRewriter.cs   CSharpSyntaxRewriter — core sort logic
            └─ MemberClassifier.cs   Maps nodes → MemberCategory + secondary sort keys
                 └─ MemberCategory.cs   Enum (15 buckets, in sort order)
CsharpierIgnore.cs  Standalone: reads .csharpierignore, tests file paths
```

The pipeline per file: **read → parse → rewrite → [CSharpier format] → compare → write**.

## Conventions

- **Namespace**: `DotnetFormatSort` (src), `DotnetFormatSort.Tests` (tests)
- **One concept per file** — do not add unrelated types to an existing file
- **Nullable + ImplicitUsings enabled** across all projects
- **Roslyn trivia**: split into *preamble* (whitespace/EOL before first significant trivia — positional, stays in slot) and *semantic* (doc comments, directives — member-attached, travels with member). Do not collapse these.
- **`#region` blocks**: treated as atomic `MemberAtom` units; sorted by the category of their first member. Interior members keep original trivia.
- **Idempotency is a hard requirement** — every code path through `Sorter.Sort` must produce identical output when run twice. The `AssertSort` test helper always checks this automatically.

## Testing

Tests live in `tests/dotnet-format-sort.Tests/UnitTest1.cs` (classes `SorterTests` and `MemberClassifierTests`).

All sort correctness tests use the `AssertSort(input, expected)` helper which:
1. Normalises line endings before comparing
2. Automatically asserts idempotency (runs the sorter a second time)

Add new tests as `[Fact]` methods on `SorterTests` using raw string literals (`"""`). Cover: the ordering rule, relevant access modifier variants, and trivia preservation if applicable.

## Key Gotchas

- **CSharpier.Core requires Roslyn ≥ 4.14.0.** If you upgrade `Microsoft.CodeAnalysis.CSharp`, ensure both projects pin the same version.
- **`Sorter.Sort` default is `runCsharpier: false`** — the CLI opt-in is via `!noFormat`. Tests call `Sorter.Sort(source)` without formatting; do not change the default.
- **Partial classes**: only members in the current file are reordered; no cross-file analysis.
- **`MemberAtom` is `private sealed`** inside `MemberSortRewriter` — don't promote it.
- **Exit codes**: only `--dry-run` / `--verify` return non-zero on changes; normal write always returns 0.
