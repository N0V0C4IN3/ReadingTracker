#!/usr/bin/env bash
# Checks on the web frontend (src/ReadingTracker.Web) that the .NET build cannot make, run by
# .githooks/pre-commit and by CI. Each one is a review finding that kept coming back:
#
#   - declarations the codebase has dropped, and why (a reviewer found -webkit-box-reflect back
#     in PR #204 after it had been replaced by markup in FlowStage);
#   - a 1000-line budget per source file, measured against where the branch left develop: a file
#     may not cross it, and a file already past it may grow by at most 50 lines in a branch.
#     Splitting such a file is the way to make room. Only files the branch changes are measured,
#     and a file git sees as moved is measured against where it came from;
#   - words written on a screen rather than in Words/, where every text the site says is kept in
#     each of its languages (tools/web-words.pl, ADR-0023).
#
# Run from anywhere: bash tools/check-web.sh
set -u

cd "$(git rev-parse --show-toplevel)" || exit 1

web=src/ReadingTracker.Web
paths=("$web/*.cs" "$web/*.razor" "$web/*.js" "$web/*.css" "$web/*.html")
budget=1000
allowance=50

failed=0
fail() { echo "check-web: $*" >&2; failed=1; }

# A declaration the codebase has dropped: its name, an extended regex for using it, matched
# without regard to case, and the reason, said where the check fails. The regex should match the
# ways code uses the property (in CSS, from JS) but not prose naming it, as the comments that say
# why it went do.
dropped() { # name regex reason
    local hits
    hits=$(git grep -n -i -E -e "$2" -- "${paths[@]}")
    [ -n "$hits" ] && fail "$1 is dropped: $3"$'\n'"$hits"
}

# The CSS declaration; the property in quotes, as JS names it in setProperty, an object key or a
# bracketed style; and the camelCase style property.
dropped -webkit-box-reflect "-webkit-box-reflect([[:space:]]*:|['\"\`])|webkitBoxReflect" \
    'Firefox never implemented it and mobile browsers drop it; the reflection is a flipped copy in Components/FlowStage.razor'

# A second theme, however it is asked for.
dropped 'The light theme' "data-theme|prefers-color-scheme|light-dark[[:space:]]*\\(" \
    'the app is dark only (#331), so a colour is said once, on :root'

# Words outside Words/.
if ! git ls-files -z -- "$web/*.cs" "$web/*.razor" | xargs -0 perl tools/web-words.pl; then
    fail "these are words on a screen: say them in $web/Words, where each text is kept in every language (docs/agents/web-frontend.md)."
fi

# The line budget.
base=$(git merge-base HEAD origin/develop 2>/dev/null)
if [ -z "$base" ]; then
    fail "no merge-base with origin/develop to measure file sizes against: run git fetch origin (CI needs fetch-depth: 0)."
else
    # Each changed file once, with the lines added and removed since the base. A rename's record
    # has an empty path, and the old and new paths follow it.
    while IFS=$'\t' read -r -d '' added removed path; do
        if [ -z "$path" ]; then
            IFS= read -r -d '' _ && IFS= read -r -d '' path
        fi
        [ -f "$path" ] || continue # deleted
        # Lines as git counts them: a last line with no newline is a line.
        lines=$(awk 'END { print NR }' "$path")
        [ "$lines" -le "$budget" ] && continue
        growth=$((added - removed))
        before=$((lines - growth))
        if [ "$before" -le "$budget" ]; then
            fail "$path is $lines lines, past the $budget-line budget: split it rather than grow it."
        elif [ "$growth" -gt "$allowance" ]; then
            fail "$path grew from $before to $lines lines since ${base:0:7}; a file already past $budget may grow by $allowance at most, so move code out of it. (If that growth came from develop, not this branch, origin/develop is stale: git fetch origin.)"
        fi
    done < <(git -c core.quotePath=false diff -M --numstat -z "$base" -- "${paths[@]}")
fi

[ "$failed" -eq 0 ] && echo "check-web: clean."
exit "$failed"
