#!/usr/bin/env bash
# Prints the CHANGELOG.md section for one version, for use as GitHub release notes.
#
#   eng/release-notes.sh VERSION [CHANGELOG]
#
# VERSION is "0.3.0" (matching a "## [0.3.0] - <date>" heading) or "Unreleased". Prints everything
# between that heading and the next "## [" heading, trimmed of blank lines at either end. Exits 1
# if the heading is missing or the section is empty, so a release cannot ship without notes.
set -euo pipefail

if [ $# -lt 1 ] || [ $# -gt 2 ]; then
  echo "usage: $0 VERSION [CHANGELOG]" >&2
  exit 2
fi
VERSION=$1
CHANGELOG=${2:-CHANGELOG.md}

NOTES=$(awk -v heading="## [$VERSION]" '
  index($0, heading) == 1 { found = 1; next }
  found && /^## \[/ { exit }
  found { print }
' "$CHANGELOG" | sed -e '/./,$!d' | sed -e ':a' -e '/^\n*$/{$d;N;ba' -e '}')

if [ -z "$NOTES" ]; then
  echo "$CHANGELOG has no '## [$VERSION]' section with content. Move the [Unreleased] entries under" \
       "a '## [$VERSION] - YYYY-MM-DD' heading before tagging." >&2
  exit 1
fi
printf '%s\n' "$NOTES"
