# Triage labels

The label strings on GitHub are the triage skill's own role names. An issue carries one category and one state; the markers go alongside.

| Kind | Labels |
| --- | --- |
| Category | `bug`, `enhancement` |
| State | `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix` |
| Severity (bugs) | `sev-1`: data loss or corruption, security, a crash. `sev-2`: a wrong result or a broken feature. `sev-3`: minor or cosmetic |
| Area | `area-library`, `area-catalog`, `area-gateway`, `area-plugin`, `area-web`: where the fault is, else where it shows |
| `in-review` | A pull request with the fix is open. The issue keeps `ready-for-agent` |
| `verified` | Closed, and seen working on `develop` afterwards |
| `regression` | Was fixed and is broken again |
| `found-by-qa` | Found by `/qa-hunt`, not reported by a person |

## Who moves what

- **The owner alone** moves a `found-by-qa` issue to `ready-for-agent` for the first time. Reopening one as a `regression` keeps the approval it had.
- **The owner takes `needs-info` off** once they have answered. Agents post from the owner's account, so an answer cannot be told from an agent's comment by its author.
- **A pull request closed without merging** leaves `in-review` behind. The owner takes it off to put the bug back in the queue.
