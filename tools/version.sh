#!/usr/bin/env bash
# Prints this checkout's version, worked out from the release tags (docs/releasing.md):
#
#   on a release tag v1.2.0          1.2.0+2a90984
#   7 commits after it               1.2.1-beta.0.7+2a90984
#   after a pre-release tag v1.3.0-rc.1, 2 commits on      1.3.0-rc.1.2+2a90984
#   no release tag yet               0.0.0-beta.0.<commits>+<commit>
#   any of these, with uncommitted changes                 ...+<commit>.dirty
#
# The rules are MinVer's (a build after a release is a pre-release of the next patch), except that
# a build between releases is labelled beta where MinVer says alpha. They are worked out
# here in git and the shell because the builds that need it cannot run MinVer: the images are
# built without .git in their context, and the pi has no .NET SDK. The compose files read it as
# RT_VERSION; tools/dev/up.sh and the pi deploy set it.
#
# Only tags shaped v<major>.<minor>.<patch> count, so the KOReader plugin's plugin-v* tags are
# never taken for the app's.
set -euo pipefail

cd "$(git rev-parse --show-toplevel)"

commit=$(git rev-parse --short=7 HEAD)
# A build of a working tree that is not its commit says so, rather than naming a commit that does
# not hold what was built. The dev sign-in switch is left out, as tools/dev/shot.mjs leaves it out:
# it is the developer's own and always changed, so counting it would mark every local build.
changes=$(git status --porcelain -- . ':(exclude)src/ReadingTracker.Web/wwwroot/appsettings.Development.json')
[ -n "$changes" ] && commit="$commit.dirty"

if ! tag=$(git describe --tags --abbrev=0 --match 'v[0-9]*.[0-9]*.[0-9]*' 2>/dev/null); then
    echo "0.0.0-beta.0.$(git rev-list --count HEAD)+$commit"
    exit
fi

base=${tag#v}
since=$(git rev-list --count "$tag..HEAD")

if [ "$since" -eq 0 ]; then
    echo "$base+$commit"
elif [[ $base == *-* ]]; then
    echo "$base.$since+$commit"
else
    IFS=. read -r major minor patch <<<"$base"
    echo "$major.$minor.$((10#$patch + 1))-beta.0.$since+$commit"
fi
