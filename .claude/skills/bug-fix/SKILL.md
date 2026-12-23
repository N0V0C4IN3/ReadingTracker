---
name: bug-fix
description: Fix one ReadingTracker bug issue end to end, from its branch to a reviewed pull request. Use when the user asks to fix a bug by issue number, or the next one in the queue.
argument-hint: "[issue]"
---

# Fix a bug

One bug, one branch, one pull request. Read `docs/agents/qa.md` first.

**Which bug.** The issue given, or the first open one in this order: `regression`, `sev-1`, `sev-2`, `sev-3`, then oldest. It has to be open, `bug` and `ready-for-agent`, without `in-review`. If the one given is not, say what is missing and stop. One with no severity goes through `/qa-backlog` first.

1. **Branch.** Make the worktree `.claude/worktrees/fix-<issue>` on `fix/<issue>-<slug>`, from the latest `origin/develop`.
2. **Fix.** Send `fixer` the issue number and the worktree's path.
3. **Test.** Run the tests of every part the diff touches yourself. If it touches `src/ReadingTracker.Web`, or the symptom is something seen on screen, get the owner's agreement to use the local stack, then send `qa-ui` to run `/verify` on the fix.
4. **Retest.** Send `retester` the issue number and the worktree's path, and nothing about the fix. `PASS, SCREEN UNCHECKED` counts as a pass only beside a `PASS` from `qa-ui` on the same commit. Afterwards `git status --short` in the worktree is empty and `HEAD` has not moved.
5. **Review.** Invoke `code-review` against `origin/develop`, from the worktree. Send real problems back to `fixer`; if any code changed, repeat steps 3 and 4.
6. **Pull request.** Push the branch and open a pull request to `develop`. Invoke `pr` for its body, then add `Fixes #<issue>` and **How to check it locally**: `git switch <branch>`, `bash tools/dev/up.sh`, and the steps to follow. Label the issue `in-review`. Remove the worktree, so the owner can switch to the branch.
7. **Report** the pull request, the cause in a sentence, the retester's verdict, and what only the owner can check.

**A try fails** when step 3 or 4 does. Send `fixer` the evidence and go again from step 2. After the third failed try, or at once when `fixer` could not build a reliable repro, comment on the issue with what was tried and what was learned, replace `ready-for-agent` with `ready-for-human`, and stop. Keep the branch, and say where it is.
