---
name: qa-backlog
description: Reproduce ReadingTracker's reported bugs and get each ready to fix. Use when the user asks to triage, check or reproduce the open bug reports.
---

# QA backlog

Turn each reported bug into a brief a fixer can start from, or a question for the owner. The rules, commands and formats are in `docs/agents/qa.md`, and the labels in `docs/agents/triage-labels.md`: read both first. Closing and fixing are other people's steps.

1. **List the bugs.** Open issues, oldest first, that are labelled `bug` or have no category and plainly describe something broken. Leave out any with a severity, `found-by-qa`, `needs-info`, `ready-for-human` or `wontfix`. Tell the user the list.
2. **Make a worktree** on the latest `origin/develop`, and note its commit.
3. **For each bug in turn:**
   1. Read it with its comments. Search open and closed issues for the same fault.
   2. Reproduce it: send `qa-api`, `qa-plugin` or `qa-ui` for its area, with the issue number and the worktree. Then run the repro it returns yourself.
   3. Record the outcome:

   | Outcome | Comment | Labels |
   | --- | --- | --- |
   | Reproduced | An agent brief, with the exact repro (test code or numbered steps) and the commit | `bug`, a severity, an area, `ready-for-agent` |
   | Not reproduced, or unclear what should happen | Triage notes: what you tried, on which commit, and questions that can be answered in a sentence | `bug`, `needs-info` |
   | Needs a device, or the owner's decision | Why, and what to try or decide | `bug`, `ready-for-human` |
   | A duplicate | A link to the other issue, and what this one adds to it | `bug`, `ready-for-human`: the owner closes it |
   | Works as an ADR or `CONTEXT.md` decided | The passage that decides it | `ready-for-human`: the owner closes it |

   An issue has one state, so take the old one off. A bug that already had a brief keeps it: add the repro.
4. **Remove the worktree and report** a table of every bug on the list: number, outcome, severity, area, and what waits on the owner.

Done when every bug listed in step 1 has a row and its labels on GitHub match it.
