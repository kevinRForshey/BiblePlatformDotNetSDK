#!/usr/bin/env bash
# Packs the library projects as they were at a release tag, for NuGet package validation.
#
#   eng/pack-baseline.sh [TAG] OUT_DIR
#
# TAG defaults to the most recent "v*" tag reachable from HEAD (needs full git history, e.g.
# actions/checkout with fetch-depth: 0). Each package lands in OUT_DIR as "<PackageId>.nupkg",
# the name Directory.Build.targets looks for. Then pack the current code with
#   dotnet pack <project> -p:PackageValidationBaselineDir=OUT_DIR
# and pack fails on any breaking public API change since TAG.
set -euo pipefail

if [ $# -eq 1 ]; then
  TAG=$(git describe --tags --abbrev=0 --match 'v[0-9]*')
  OUT=$1
elif [ $# -eq 2 ]; then
  TAG=$1
  OUT=$2
else
  echo "usage: $0 [TAG] OUT_DIR" >&2
  exit 2
fi

LIBRARIES=(
  Platform.API.Models
  BiblePlatform.UsfmReferences
  Platform.API
  Platform.SDK.Services
  Platform.SDK.Components
)

mkdir -p "$OUT"
OUT=$(cd "$OUT" && pwd)
WORKTREE=$(mktemp -d)
trap 'git worktree remove --force "$WORKTREE" >/dev/null 2>&1 || true' EXIT

echo "Packing baseline packages from $TAG"
git worktree add --detach --quiet "$WORKTREE" "$TAG"
# nuget.config declares ./packages as a local source, which must exist at restore time.
mkdir -p "$WORKTREE/packages"

RAW="$WORKTREE/.baseline-packages"
for project in "${LIBRARIES[@]}"; do
  if [ -d "$WORKTREE/$project" ]; then
    dotnet pack "$WORKTREE/$project" -c Release -o "$RAW" -p:EnablePackageValidation=false --nologo -v q
  else
    echo "  $project does not exist at $TAG; it will be packed without a baseline"
  fi
done

# Strip the version so Directory.Build.targets can find each baseline by PackageId alone.
for package in "$RAW"/*.nupkg; do
  name=$(basename "$package")
  id=$(echo "$name" | sed -E 's/\.[0-9]+\.[0-9]+\.[0-9]+([-+][^/]*)?\.nupkg$//')
  cp "$package" "$OUT/$id.nupkg"
  echo "  baseline $name -> $id.nupkg"
done
