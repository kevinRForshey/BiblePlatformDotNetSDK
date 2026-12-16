#!/usr/bin/env bash
# Builds the documentation site (docs/docfx.json) into docs/_site.
#
#   eng/build-docs.sh [--strict]
#
# The guides in docs/ link to source files, READMEs and workflows elsewhere in the repo with
# relative paths, which work when browsing on GitHub but point outside the site. This builds from
# a staged copy of docs/ (.docs-build/, git-ignored) in which every link that leaves docs/ is
# rewritten to the file's GitHub URL on Main, so the sources keep their relative links.
#
# --strict fails the build on any broken link or unresolved cross-reference (CI uses this).
set -euo pipefail

ROOT=$(cd "$(dirname "$0")/.." && pwd)
REPO_URL=${DOCS_REPO_URL:-https://github.com/${GITHUB_REPOSITORY:-kevinRForshey/BiblePlatformDotNetSDK}}
STAGE="$ROOT/.docs-build"

rm -rf "$STAGE"
cp -r "$ROOT/docs" "$STAGE"
rm -rf "$STAGE/_site" "$STAGE/api/.manifest" "$STAGE"/api/*.yml

python3 - "$ROOT" "$STAGE" "$REPO_URL" <<'PY'
import os, re, sys
root, stage, repo_url = sys.argv[1:]
docs = os.path.join(root, "docs")
link = re.compile(r"(\]\()([^)\s#]+)(#[^)\s]*)?(\))")
for dirpath, _, files in os.walk(stage):
    for name in files:
        if not name.endswith(".md"):
            continue
        path = os.path.join(dirpath, name)
        source_dir = os.path.join(docs, os.path.relpath(dirpath, stage))
        def rewrite(m):
            target = m.group(2)
            if re.match(r"^[a-z]+:", target) or target.startswith("/"):
                return m.group(0)
            resolved = os.path.normpath(os.path.join(source_dir, target))
            if os.path.commonpath([resolved, docs]) == docs:
                return m.group(0)
            rel = os.path.relpath(resolved, root).replace(os.sep, "/")
            kind = "tree" if os.path.isdir(resolved) else "blob"
            return f"{m.group(1)}{repo_url}/{kind}/Main/{rel}{m.group(3) or ''}{m.group(4)}"
        with open(path, encoding="utf-8") as f:
            text = f.read()
        with open(path, "w", encoding="utf-8") as f:
            f.write(link.sub(rewrite, text))
PY

cd "$STAGE"
LOG=$(mktemp)
dotnet docfx docfx.json --output "$ROOT/docs/_site" 2>&1 | tee "$LOG"
if [ "${1:-}" = "--strict" ] && grep -qE "warning (InvalidFileLink|InvalidBookmark|UidNotFound|InvalidCref)" "$LOG"; then
  echo "Broken links or cross-references in the docs; see the warnings above." >&2
  exit 1
fi
