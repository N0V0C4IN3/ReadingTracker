---
name: qa-recheck
description: Check that ReadingTracker's closed bugs are still fixed on develop, and reopen the ones that are not. Use when the user asks to recheck, verify or regression-test fixed bugs, or before a release.
---

# QA recheck

Read `docs/agents/qa.md` first.

1. **Make a worktree** on the latest `origin/develop`, note its commit, and run all the tests: the four .NET projects, the plugin's specs and `tools/check-web.sh`. A failure is evidence for step 3, or a new bug to report.
2. **List the bugs:** closed, labelled `bug`, without `verified`. Leave out those closed as a duplicate or not planned, and `wontfix`.
3. **Repeat each one's repro** on that commit: its regression test when it has one that asserts the symptom, otherwise its steps, through `qa-api`, `qa-plugin` or `qa-ui`. Say which in the comment.

   | Outcome | On the issue |
   | --- | --- |
   | Works | Comment the evidence and the commit. Add `verified`, remove `in-review` |
   | Broken | Comment the repro and its output. Reopen, remove `in-review`, `verified` and any other state, add `regression` and `ready-for-agent` |
   | Can't be checked here (a Kindle, a real phone) | Comment what to try, unless an earlier comment already says. Labels stay |

4. **Regression tests.** Fixed bugs with no test at an agreed seam get one, together, on `test/recheck-<date>` in a pull request of its own to `develop`, with their checklist rows. See each test fail with the fix undone before it counts.
5. **Remove the worktree and report** a table of every bug listed, with what the owner has to check by hand.

Done when every bug from step 2 has a row, and its issue says how it was judged or what to try.
