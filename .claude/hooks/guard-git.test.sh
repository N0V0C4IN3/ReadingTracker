#!/usr/bin/env bash
# Checks guard-git.mjs against commands it must stop and commands it must let through, in throwaway
# repositories. Run it after changing the hook: bash .claude/hooks/guard-git.test.sh
set -u

hook="$(cd "$(dirname "$0")" && pwd)/guard-git.mjs"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

# One checkout on a fix branch, one on develop, one on a branch that pushes to develop.
for at in fix develop tracking; do
    git init -q -b develop "$tmp/$at"
    git -C "$tmp/$at" -c user.name=t -c user.email=t@example.test -c core.hooksPath=/dev/null commit -q --allow-empty -m start
done
git -C "$tmp/develop" branch other
git -C "$tmp/develop" branch away
git -C "$tmp/fix" branch feat
git -C "$tmp/fix" switch -q -c fix/1-x
git -C "$tmp/tracking" remote add origin "$tmp/develop"
git -C "$tmp/tracking" fetch -q origin
git -C "$tmp/tracking" switch -q -c fix/2-y --track origin/develop
git -C "$tmp/tracking" config push.default upstream

count=0
check() { # expected exit, checkout, command
    count=$((count + 1))
    (
        jq -n --arg c "$3" --arg d "$tmp/$2" '{cwd: $d, tool_input: {command: $c}}' | node "$hook" >/dev/null 2>&1
        got=$?
        [ "$got" = "$1" ] || { echo "FAIL: on $2, expected $1, got $got: $3"; echo x >>"$tmp/failed"; }
    ) &
    [ $((count % 16)) -eq 0 ] && wait
}
blocked() { check 2 "$@"; }
allowed() { check 0 "$@"; }

# develop and master
blocked fix 'git push origin develop'
blocked fix 'git push origin master'
blocked fix 'git push origin HEAD:develop'
blocked fix 'git push origin fix/1-x:refs/heads/master'
blocked fix 'git push origin origin/master:develop'
blocked fix 'git push origin :develop'
blocked fix 'git push origin --delete develop'
blocked fix 'git push -u origin fix/1-x develop'
blocked fix 'git push --all origin'
blocked fix 'git push --mirror'
blocked fix 'git push origin "refs/heads/*"'
blocked fix 'git push origin "$BRANCH"'
blocked fix 'git push origin $(git branch --show-current)'
blocked develop 'git push'
blocked develop 'git push origin'
blocked develop 'git push origin HEAD'
blocked develop 'git push 2>&1 | tail -3'
blocked develop 'git push origin > push.log 2>&1'
blocked fix 'git push origin develop>push.log'
blocked tracking 'git push'
blocked fix "git -C $tmp/develop push"
blocked fix "cd $tmp/develop && git push"
blocked fix 'git checkout develop && git push'
blocked fix 'git switch develop; git push origin HEAD'
blocked fix 'gh api -X PATCH repos/o/r/git/refs/heads/develop -f sha=abc'
# force
blocked fix 'git push --force origin fix/1-x'
blocked fix 'git push -f'
blocked fix 'git push -uf origin fix/1-x'
blocked fix 'git push --force-with-lease origin fix/1-x'
blocked fix 'git push origin +fix/1-x'
# merges
blocked fix 'gh pr merge 12 --merge'
blocked fix 'gh pr merge'
blocked fix 'gh pr -R o/r merge 12'
blocked fix 'gh api -X PUT repos/o/r/pulls/12/merge'
blocked fix 'gh api graphql -f query="mutation { mergePullRequest(input: {}) { clientMutationId } }"'
# losing work, skipping the hook
blocked fix 'git reset --hard'
blocked fix 'git reset --hard origin/develop'
blocked fix 'git fetch && git reset HEAD~1 --hard'
blocked fix 'git clean -f'
blocked fix 'git clean -fdx'
blocked fix 'git clean -d --force'
blocked fix 'git commit --no-verify -m x'
blocked fix 'git commit -n -m x'
blocked fix 'git commit -anm x'
blocked fix 'git push --no-verify origin fix/1-x'
blocked fix 'git -c core.hooksPath=/dev/null commit -m x'
# however it is written
blocked fix 'cd x; GIT_TRACE=1 git push origin develop'
blocked fix 'bash -c "git push origin develop"'
blocked fix 'eval "git push origin develop"'
blocked fix 'echo "$(git push origin develop)"'
blocked fix $'git push \\\n  origin develop'
blocked fix $'git push `\n  origin develop'
blocked fix $'git add .\ngit push origin develop'
blocked fix $'bash <<EOF\ngit push origin develop\nEOF'
blocked fix $'cat > f <<\'EOF\'\nit\'s\nEOF\ngit push origin develop'
blocked fix $'# don\'t\ngit push origin develop'
blocked fix $'# don\'t\ngit push origin develop -o \'x\''
blocked fix 'if true; then git push origin develop; fi'
blocked fix '& "C:\Program Files\Git\cmd\git.exe" push origin develop'
blocked fix "git push 'origin' 'develop'"

blocked fix 'if ($?) {git push origin develop}'
blocked fix 'try {git push origin develop} catch {}'
blocked fix 'if ($x) {git reset --hard}'
blocked fix "Set-Location -Path '$tmp/develop'; git push"
blocked fix "Push-Location '$tmp/develop'; git push"
blocked fix "sl '$tmp/develop'; git push"
blocked fix 'cd "$d" && git push'
blocked fix 'git -C "$d" push origin HEAD'
blocked fix 'iex "git push origin develop"'
blocked fix 'bash -ec "git push origin develop"'
blocked fix 'Git push origin develop'
blocked fix 'git clean -fdx -ebin'
blocked fix 'git config core.hooksPath /dev/null'
blocked fix 'git config --unset core.hooksPath'
blocked fix 'gh api -X POST repos/o/r/git/refs -f ref=refs/heads/develop -f sha=abc'
blocked fix 'gh api -X PUT repos/o/r/contents/README.md -f branch=develop'
blocked fix 'gh api --method=PUT repos/o/r/pulls/12/merge'
# several checkouts in one command
blocked develop "git -C $tmp/fix switch -c fix/9 && git push"
blocked develop "git -C $tmp/fix switch feat && git push"
blocked fix "git switch -c fix/9 && cd $tmp/develop && git push"
blocked develop "(cd $tmp/fix && git status); git push"
blocked develop "cd $tmp/fix && git status && cd - && git push"
blocked develop "pushd $tmp/fix; git status; popd; git push"
blocked fix 'git switch develop && git switch -c fix/9 && git switch - && git push'
blocked fix 'git config unset core.hooksPath'
blocked fix 'gh issue comment 5 --body "try `git push origin develop` now"'
blocked fix 'gh api -X PUT repos/o/r/contents/README.md -f message=x -f content=eA=='
blocked fix 'gh api -X PATCH repos/o/r/git/refs/heads/master -F force=true -f sha=abc'

# branches and tags
allowed fix "(cd $tmp/develop && git pull); git push"
allowed fix "cd $tmp/develop && git pull && cd - && git push"
allowed fix "pushd $tmp/develop; git pull; popd; git push"
allowed fix "git -C $tmp/develop switch develop && git push"
allowed fix "cd $tmp/develop && git switch develop && git pull && cd $tmp/fix && git push"
allowed fix 'git switch develop && git pull && git switch - && git push'
allowed fix 'git checkout develop && git checkout - && git push'
allowed develop 'git switch --create fix/9 && git push -u origin HEAD'
allowed develop 'git switch --create=fix/9 && git push -u origin HEAD'
allowed fix 'git push --follow-tags origin fix/1-x'
allowed fix 'git push'
allowed fix 'git push -u origin fix/1-x'
allowed fix 'git push -u origin HEAD'
allowed fix 'git push origin test/3-streak'
allowed fix 'git push origin chore/qa-workflow'
allowed fix 'git push origin feat/new'
allowed fix 'git push origin fix/develop-label'
allowed fix 'git push origin plugin-v0.4.0-beta.294'
allowed fix 'git push origin --delete fix/1-x'
allowed fix 'git push -u origin fix/1-x 2>&1 | tail -3'
allowed develop 'git push origin fix/1-x'
allowed develop 'git switch -c fix/9-z && git push -u origin HEAD'
allowed develop "git -C $tmp/fix push"
allowed develop 'git switch other && git push'
allowed fix 'git push origin fix/1-x > develop'
allowed develop 'git push origin --tags'
allowed fix 'git push origin "refs/tags/v*"'
allowed fix 'cd "$d" && git push origin fix/1-x'
allowed fix 'git checkout develop -- src/a.cs && git push'
allowed tracking 'git fetch && git switch away && git push'
allowed fix 'git push origin fix/1-x *> log.txt'
# everyday commands
allowed fix 'gh api -X GET repos/o/r/actions/runs -f branch=develop'
allowed fix 'gh api graphql -f query="{ repository(owner:\"o\",name:\"r\") { ref(qualifiedName:\"refs/heads/develop\") { name } } }"'
allowed fix 'gh api repos/o/r/issues/5/comments -f body="it moved refs/heads/develop, then pulls/5/merge"'
allowed fix 'gh api -X PUT repos/o/r/contents/README.md -f message=x -f branch=fix/1-x'
allowed fix 'gh issue comment 5 --body "try \`git push origin develop\` now"'
allowed fix 'gh api repos/o/r/git/refs/heads/develop --jq .object.sha'
allowed fix 'gh api repos/o/r/pulls/12/merge'
allowed fix 'gh api -X DELETE repos/o/r/git/refs/heads/develop-x'
allowed fix 'gh api repos/o/r/pulls -f head=fix/1-x -f base=develop'
allowed fix 'git config core.hooksPath'
allowed fix 'git config core.hooksPath .githooks'
allowed fix 'git show HEAD@{1}'
allowed fix $'gh issue comment 5 --body-file - <<\'EOF\'\n```\ngit reset --hard\n```\nEOF'
allowed fix 'git fetch origin && git merge origin/develop'
allowed fix 'git reset --soft HEAD~1'
allowed fix 'git reset HEAD file.cs'
allowed fix 'git clean -n'
allowed fix 'git clean -nfd'
allowed fix 'git log --oneline origin/develop..HEAD'
allowed fix 'git checkout -b fix/2-y origin/develop'
allowed fix 'git commit -m "no-verify and git push origin develop, in words"'
allowed fix 'git commit -mnew'
allowed fix 'git commit -am "never git reset --hard"'
allowed fix 'gh pr create --base develop --title "Stop gh pr merge" --body x'
allowed fix 'gh pr view 12 --json mergeable'
allowed fix 'gh issue comment 5 --body "ran git reset --hard, then git push --force"'
allowed fix $'gh issue comment 5 --body-file - <<\'EOF\'\ngit push origin develop\nit\'s broken\nEOF'
allowed fix $'git commit -F - <<\'EOF\'\nDon\'t git push origin develop\nEOF'
allowed fix $'git commit -m @\'\nDon\'t git push --force\n\'@'
allowed fix 'grep -rn "git push origin develop" docs'
allowed fix 'git merge --no-verify-signatures fix/2-y'
allowed fix 'dotnet test'
wait

if [ -s "$tmp/failed" ]; then
    echo "guard-git: $(wc -l <"$tmp/failed") of $count failed." >&2
    exit 1
fi
echo "guard-git: $count commands judged as expected."
