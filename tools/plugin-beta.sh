#!/usr/bin/env bash
# Publishes a test build of the KOReader plugin from this branch, for trying it on a device
# before it is merged (readingtracker.koplugin/README.md, Versions).
#
# Tags the branch plugin-v<_meta.lua's version>.<ticket>: plugin-v0.4.0-beta.294 for the first
# build of #294's branch, then .294.1, .294.2 for the next. Pushing the tag makes CI build the zip
# and publish it as a GitHub pre-release, which a device offers with "Offer beta versions" on.
#
# The ticket is read from the branch name (feat/294-…); _meta.lua must say -beta, as it does on
# develop. The work must be committed and pushed: the tag names the commit, not the working tree.
set -euo pipefail

cd "$(git rev-parse --show-toplevel)"

branch=$(git rev-parse --abbrev-ref HEAD)
ticket=$(printf '%s' "$branch" | sed -n 's|^[^/]*/\([0-9][0-9]*\)-.*$|\1|p')
if [ -z "$ticket" ]; then
    echo "The branch $branch is not named for a ticket: name it like feat/294-what-it-does." >&2
    exit 1
fi

meta=$(sed -n 's/^ *version = "\(.*\)",.*$/\1/p' readingtracker.koplugin/_meta.lua)
case "$meta" in
    *-beta) ;;
    *)
        echo "readingtracker.koplugin/_meta.lua says $meta; a test build needs the next release's number with -beta, like 0.4.0-beta." >&2
        exit 1
        ;;
esac

# A beta of a version already released would sort below that release, and no device would ever
# be offered it: _meta.lua has to say the next release's number first.
git fetch -q --tags origin
released=$(git tag -l 'plugin-v[0-9]*' | sed 's/^plugin-v//' | grep -v -- - | sort -V | tail -n 1)
if [ -n "$released" ] && [ "$(printf '%s\n%s\n' "${meta%-beta}" "$released" | sort -V | tail -n 1)" = "$released" ]; then
    echo "plugin-v$released is already released, and _meta.lua says $meta: set it to the next release's number with -beta first." >&2
    exit 1
fi

# The same exception as tools/version.sh: the dev sign-in switch is the developer's own.
if [ -n "$(git status --porcelain -- . ':(exclude)src/ReadingTracker.Web/wwwroot/appsettings.Development.json')" ]; then
    echo "There are uncommitted changes; commit them first, so the build is what is on the branch." >&2
    exit 1
fi

if [ "$(git rev-parse HEAD)" != "$(git rev-parse "origin/$branch" 2>/dev/null || true)" ]; then
    echo "origin/$branch is not this commit; push the branch first." >&2
    exit 1
fi

tag="plugin-v$meta.$ticket"
if git rev-parse -q --verify "refs/tags/$tag" >/dev/null; then
    n=1
    while git rev-parse -q --verify "refs/tags/$tag.$n" >/dev/null; do
        n=$((n + 1))
    done
    tag="$tag.$n"
fi

git tag -a "$tag" -m "${tag#plugin-v}: a test build of #$ticket"
git push -q origin "$tag"
echo "Pushed $tag. CI publishes it as a pre-release: https://github.com/$(gh repo view --json nameWithOwner -q .nameWithOwner)/actions"
