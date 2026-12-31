#!/usr/bin/env bash
# Prints the next release tag (vX.Y.Z) for HEAD, or nothing when there is nothing new to release.
# Patch bump by default; "#minor" / "#major" in any commit message since the last release bumps that part.
set -euo pipefail

is_release_tag() { grep -E '^v[0-9]+\.[0-9]+\.[0-9]+$'; }

# Already released (or tagged by hand) -> nothing to do.
if git tag --points-at HEAD | is_release_tag >/dev/null; then exit 0; fi

highest="$(git tag -l 'v*' | is_release_tag | sort -V | tail -1 || true)"
if [ -z "$highest" ]; then echo v1.0.0; exit 0; fi

# Only changes to what ships (the app and the demo pac in the zip) make a release;
# docs, screenshots, tests and CI changes alone don't.
nearest="$(git describe --tags --abbrev=0 --match 'v[0-9]*.[0-9]*.[0-9]*' HEAD 2>/dev/null || true)"
range="${nearest:+$nearest..}HEAD"
shipped_changes="$(git diff --name-only "${nearest:-$(git hash-object -t tree /dev/null)}" HEAD -- src samples)"
[ -z "$shipped_changes" ] && exit 0

IFS=. read -r major minor patch <<<"${highest#v}"
log="$(git log --format=%B "$range")"
if grep -q '#major' <<<"$log"; then echo "v$((major + 1)).0.0"
elif grep -q '#minor' <<<"$log"; then echo "v$major.$((minor + 1)).0"
else echo "v$major.$minor.$((patch + 1))"
fi
