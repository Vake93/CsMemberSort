# dotnet-format-sort

A .NET CLI tool that rewrites C# source files so that class members appear in a canonical order using the Roslyn SDK.

## Installation

```bash
dotnet tool install --global dotnet-format-sort
```

Or install from a local build:

```bash
dotnet pack src/dotnet-format-sort/dotnet-format-sort.csproj -c Release -o ./artifacts
dotnet tool install --global --add-source ./artifacts dotnet-format-sort
```

## Usage

```
dotnet format-sort <paths...> [options]
```

### Arguments

| Argument | Description |
|----------|-------------|
| `paths`  | One or more file paths, glob patterns, or directories. When a directory is given, all `*.cs` files are processed recursively by default. |

### Options

| Option | Description |
|--------|-------------|
| `--dry-run`, `-d` | Print a unified diff for each file that would change and exit with code `1` if any changes are needed. File is not modified. |
| `--verify` | Like `--dry-run` but silent — just returns exit code `1` if any file would change. Useful in CI. |
| `--backup`, `-b` | Write a `.bak` copy of each file before overwriting it. |
| `--no-recurse` | Do not recurse into sub-directories when a directory is given. |

### Examples

```bash
# Sort a single file
dotnet format-sort src/MyClass.cs

# Sort all C# files in a directory (recursive)
dotnet format-sort src/

# Sort only the top-level directory
dotnet format-sort src/ --no-recurse

# Preview changes without writing
dotnet format-sort src/ --dry-run

# CI: fail if any file is out of order (silent)
dotnet format-sort src/ --verify && echo "All files in order"

# Sort with backup
dotnet format-sort src/MyClass.cs --backup
```

## Member ordering spec

Within each class, struct, or record, members are reordered as follows:

| # | Category |
|---|----------|
| 1 | `const` fields |
| 2 | Static readonly fields, then static mutable fields |
| 3 | Static constructor |
| 4 | Instance readonly fields, then instance mutable fields |
| 5 | Constructors (`public` → `internal` → `protected` → `private`) |
| 6 | Finalizer (`~ClassName`) |
| 7 | Events |
| 8 | Properties (by access: `public` → `internal` → `protected` → `private`; static before instance) |
| 9 | Indexers |
| 10 | Operators (unary → binary → comparison → conversions) |
| 11 | Methods (by access; static before instance) |
| 12 | Explicit interface implementations (properties, then methods) |
| 13 | Partial method declarations |
| 14 | Nested types (classes, structs, enums, interfaces, delegates) |

### Guarantees

- **Roslyn-based**: parsing and rewriting use `Microsoft.CodeAnalysis.CSharp` — no string or regex manipulation.
- **Trivia preserved**: blank lines, XML doc comments, inline comments, `#region` blocks, and preprocessor directives are all preserved. Doc comments travel with their member; blank lines between members stay at their positional slot.
- **Idempotent**: running the tool twice produces the same output.
- **Partial classes**: only members present in the current file are reordered; no cross-file analysis.
- **`#region` blocks**: treated as atomic units and sorted by the category of their first member.
- **Recursive**: nested types are sorted independently and recursively.

## Building from source

```bash
git clone <repo>
cd CsMemberSort
dotnet build
dotnet test
```

Requirements: .NET 10 SDK (`dotnet --version` should return `10.x`).
