#!/usr/bin/env bash
# Tests for next-version.sh against throwaway git repos. Run: bash scripts/test-next-version.sh
set -euo pipefail
script="$(cd "$(dirname "$0")" && pwd)/next-version.sh"
fails=0

repo() {  # fresh repo with one code commit
  cd "$(mktemp -d)"
  git init -q -b main
  git config user.email t@t; git config user.name t
  mkdir -p src docs; echo a > src/a.cs; git add -A; git commit -qm "first"
}
commit() {  # commit <file> <message>
  mkdir -p "$(dirname "$1")"; echo "$RANDOM" >> "$1"; git add -A; git commit -qm "$2"
}
expect() {  # expect <want> <what>
  local got; got="$(bash "$script")"
  if [ "$got" = "$1" ]; then echo "PASS $2"; else echo "FAIL $2: want '$1' got '$got'"; fails=$((fails+1)); fi
}

repo;                                         expect v1.0.0 'no tags yet -> v1.0.0'
repo; git tag v1.0.0;                         expect ''     'HEAD already tagged -> nothing'
repo; git tag v1.0.0; commit src/a.cs fix;    expect v1.0.1 'code change -> patch bump'
repo; git tag v1.0.0; commit docs/GUIDE.md d; commit README.md r; commit docs/img/x.png s
                                              expect ''     'docs-only changes -> nothing'
repo; git tag v1.0.0; commit docs/GUIDE.md d; commit src/a.cs fix
                                              expect v1.0.1 'docs + code -> patch bump'
repo; git tag v1.0.0; commit src/a.cs "feat #minor"; commit src/a.cs fix
                                              expect v1.1.0 '#minor anywhere since last tag'
repo; git tag v1.4.2; commit src/a.cs "big #major"; commit src/a.cs "x #minor"
                                              expect v2.0.0 '#major beats #minor'
repo; git tag v1.0.0; commit src/a.cs a; git tag v1.0.1; commit src/a.cs b
                                              expect v1.0.2 'counts from the newest tag'
repo; git tag v2.0.0; commit src/a.cs a; git tag v1.0.5; commit src/a.cs b
                                              expect v2.0.1 'numbers from the highest version tag, not the nearest'
repo; git tag v1.0.0; git tag build-7; git tag v1.0.0-beta; commit src/a.cs a
                                              expect v1.0.1 'ignores non-release tags'
repo; git tag v1.0.0; commit .github/workflows/ci.yml c; commit scripts/x.ps1 s; commit tests/T.cs t
                                              expect ''     'CI, script and test changes alone -> nothing (exe unchanged)'
repo; git tag v1.0.0; commit samples/demo.pac p
                                              expect v1.0.1 'sample pac change -> patch bump (it ships in the zip)'

[ "$fails" -eq 0 ] && echo "All next-version tests passed." || { echo "$fails failed"; exit 1; }
