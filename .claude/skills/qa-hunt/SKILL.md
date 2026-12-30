---
name: qa-hunt
description: Hunt for bugs nobody has reported in ReadingTracker and file each as an issue. Use when the user asks to look for new bugs or explore an area for faults.
argument-hint: "[library|catalog|gateway|plugin|web] [--force]"
---

# QA hunt

Read `docs/agents/qa.md` first.

**Known bugs come before new ones.** If any open `bug` is `ready-for-agent`, list them and stop, unless the user passed `--force`. This holds for a hunt you were not given `--force` for, however good the reason looks.

1. **Make a worktree for each agent** you will send, on the latest `origin/develop`, and run all the tests in one of them. Note the commit.
2. **Hunt.** Send the agents in parallel, each with its worktree: `qa-api` for library, catalog and gateway; `qa-plugin` for plugin; `qa-ui` for web, once the owner has agreed to the local stack being used. No area given means all three.
3. **Reproduce every finding yourself** in a clean worktree, from the report alone. Check its expected result against the source it cites. Drop what you cannot repeat, and say so in the summary.
4. **Search open and closed issues** for each. The same fault open: comment there. Closed as completed and back: treat it as `/qa-recheck` treats a broken one. Closed as not planned, a duplicate or `wontfix`, or decided in an ADR: the owner has answered, so it goes in the summary and nowhere else.
5. **Create one issue per new bug**, in the bug template's sections, with the exact repro and the failing test's code in it. Labels: `bug`, `needs-triage`, `found-by-qa`, a severity, an area. The test stays in the issue: nothing is committed.
6. **Update the owner, not the queue.** Remove the worktrees and end with a summary: issues created by severity, findings dropped and why, what held, what needs a device, and questions no source answers. The owner decides which become `ready-for-agent`.
