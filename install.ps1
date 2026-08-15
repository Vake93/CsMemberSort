#Requires -Version 5.1
$ErrorActionPreference = "Stop"

$RepoRoot = $PSScriptRoot
$Project = Join-Path $RepoRoot "src\dotnet-format-sort\dotnet-format-sort.csproj"
$Artifacts = Join-Path $RepoRoot "artifacts"

Write-Host "==> Building and packing dotnet-format-sort..."
dotnet pack "$Project" -c Release -o "$Artifacts" --nologo -v minimal

Write-Host "==> Uninstalling any existing version (if present)..."
try { dotnet tool uninstall --global dotnet-format-sort *>$null } catch {}

Write-Host "==> Installing dotnet-format-sort globally..."
dotnet tool install --global --add-source "$Artifacts" dotnet-format-sort

Write-Host ""
Write-Host "Done. Run: dotnet format-sort --help"
