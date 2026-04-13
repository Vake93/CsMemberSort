#!/usr/bin/env bash
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$REPO_ROOT/src/dotnet-format-sort/dotnet-format-sort.csproj"
ARTIFACTS="$REPO_ROOT/artifacts"

echo "==> Building and packing dotnet-format-sort..."
dotnet pack "$PROJECT" -c Release -o "$ARTIFACTS" --nologo -v minimal

echo "==> Uninstalling any existing version (if present)..."
dotnet tool uninstall --global dotnet-format-sort 2>/dev/null || true

echo "==> Installing dotnet-format-sort globally..."
dotnet tool install --global --add-source "$ARTIFACTS" dotnet-format-sort

echo ""
echo "Done. Run: dotnet format-sort --help"
