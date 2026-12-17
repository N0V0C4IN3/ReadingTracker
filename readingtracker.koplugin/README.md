# ReadingTracker for KOReader

Links the book you open on your e-reader to your ReadingTracker shelf, and reports where you
are as you read. Works with a **device token** rather than a Google sign-in, since an e-reader
cannot do one of those.

## Install

1. In the ReadingTracker web app, open the account menu → **Devices**, name your device and
   create a token. Copy it — it is shown once.
2. Download `readingtracker.koplugin.zip` from the latest release and unzip it into KOReader's
   `plugins/` folder, so you have `plugins/readingtracker.koplugin/main.lua`.
3. In that folder, copy `readingtracker_config.example.lua` to `readingtracker_config.lua` and
   fill in your Gateway's address and the token.
4. Restart KOReader. While reading, **ReadingTracker** is the last entry of the first menu tab (the one
   with contents and bookmarks); in the file manager it is under the tools tab.

## Updating

From 0.3.0 the plugin updates itself over wifi; this install by hand is the last one.

- **Check for updates** in the plugin's menu asks GitHub for the newest plugin release and says
  which version you have. If there is a newer one, you are asked: *Update now*, *Later* or
  *Skip this version*.
- **Once a day**, when the device is already on wifi, it checks by itself and only speaks up when
  there is something new it has not been told to skip. Turn that off with **Check for updates
  once a day on wifi**. Like everything else here, it never turns wifi on.
- **Update now** downloads the release's zip, unpacks it beside the plugin, checks that it is a
  whole plugin, carries your `readingtracker_config.lua` over, and only then swaps the folders.
  If anything fails on the way, the plugin is left as it was and you are told where to get the
  release by hand. Restart KOReader when it asks, and the new version is the one running.
- **Only GitHub's own release is installed.** KOReader does not check certificates, so the
  plugin does it for its update requests: GitHub's certificate must chain to an authority in
  Mozilla's bundle (`readingtracker/certs/roots.pem`) and must be for the host asked, and the
  zip must be this repository's release file, fetched over https all the way. Someone on the
  same wifi cannot pass off a release. Refresh the bundle from curl.se in a release now and then.
- A proxy set in KOReader's network settings cannot carry these requests; with one set, the
  plugin says so, and installing by hand still works.
- A zip holding a link, or a path that would land outside the plugin, is refused whole.
- Unpacking uses KOReader's own archiver. On a KOReader too old to have one, the plugin says so,
  and installing by hand still works.
- **Offer beta versions** (from 0.3.3, off unless you turn it on) offers betas as well: test
  builds of a change before it is released, named for the next release, `-beta`, and the
  ticket they test (`0.4.0-beta.294`; `.294.1` for its next build). With it on, the beta
  published last is offered when it is not the one you have and not older than the release you
  run; the release a beta leads to is offered over it, on or off. Turn it off to go back to
  releases only: the next release newer than your beta is offered as usual.
- To follow a fork's releases, set `update_repo = "owner/name"` in `readingtracker_config.lua`;
  it works whether or not the rest of the config is filled in.

## What it does

- **Opening a book with an ISBN** in its metadata looks the book up. If it is already on your
  shelf it is linked silently; if not, you are asked once whether to add it — *Yes*, *Not now*
  (asked again next time), or *Never for this document* — with the book's cover, where it has
  one, so you can see it is the book in your hands.
- **A book with no ISBN**, or one the library does not know, asks once whether to search: the
  title and author are filled in from the file, you pick the right result — each shown with its
  cover, fetched a page at a time — and it is added to your shelf and linked. Nothing found? Add
  it by hand from the same place. Covers come through ReadingTracker, never from the cover
  sites directly; one that cannot be fetched is a plain box, and the book can still be picked.
- **While you read**, where you are is reported as a percentage of the document — when you
  close the book, when the device sleeps, and every five minutes while paging (the interval is
  in the menu). ReadingTracker turns each report into a reading session and shows the position
  on your shelf card. A report that cannot be sent is kept and sent at the next chance, with the
  time you actually read.
- **Reaching the last page** asks, once, whether to mark the book finished — the same question
  the web app asks at 100%. Never asked about a book already finished. A re-read of a book
  tracked in pages logs sessions as you go; one tracked in percent records nothing until you pass
  what you had already read, so log a percent re-read by hand in the web app.
- **Save to ReadingTracker**, in the menu KOReader shows when you select text, keeps the passage
  as a Quote on the book's page in ReadingTracker: the words, your note, where it is and the
  chapter. Selected text is made a highlight first; save a highlight again (tap it, then *…*)
  after changing its note, and the Quote's note follows — *Updated* rather than *Saved*. On a
  document that is not linked yet, saving links it first, the same way as opening does; back
  out and nothing is kept. Offline, the Quote is kept and sent at the next chance. Deleting or
  restyling the highlight afterwards changes nothing in ReadingTracker.
- The menu shows what the document is linked to, lets you link it to a different book, unlink
  it, sync now, or change its reading status — Want to Read, Reading, On Hold, Dropped or
  Finished — the way the shelf's drop-down does.

Nothing is sent while the device is offline; the plugin tries again at the next chance and
never turns wifi on by itself.

## Developing

Everything the plugin decides lives in `readingtracker/app.lua`, driven through the handlers
KOReader calls, against an `env` that `main.lua` builds from KOReader and the specs fake. The
specs run on LuaJIT — what KOReader runs — via Docker, without installing Lua:

```sh
spec/run.sh
```

CI runs the same suite and builds the release zip.

### Versions

`_meta.lua`'s `version` says which build a device runs:

| Build | Version | Where it comes from |
|---|---|---|
| `develop` | `0.4.0-beta` | `_meta.lua`: the next release's number with `-beta` |
| A test build of a ticket's branch | `0.4.0-beta.294` | a `plugin-v0.4.0-beta.294` tag; CI stamps it into the zip |
| A second test build of the same ticket | `0.4.0-beta.294.1` | the same, one up |
| A release | `0.4.0` | `_meta.lua`, set for the release |

A beta sorts below its release and above the release before, as SemVer orders them, so a device
on `0.4.0-beta.294` is offered `0.4.0` when it comes out. Between betas, the updater goes by
which was published last, not by number: the number is the ticket, not the build.

**A test build to try on a device.** From a branch named for its ticket (`feat/294-…`), with
the work committed:

```sh
tools/plugin-beta.sh
```

It tags the branch `plugin-v<_meta.lua's version>.<ticket>` (`.294.1`, `.294.2` for later builds
of the same ticket) and pushes the tag. CI builds the zip and publishes it as a GitHub
pre-release. On the device, turn on *Offer beta versions* in the ReadingTracker menu and *Check
for updates*; only devices with that on are offered betas (from 0.3.3; a device on an older
plugin updates to a release first). A CI run's zip, from a pull request or `develop`, says
`_meta.lua`'s own `0.4.0-beta`: it is for installing by hand, below every tagged beta.

**A release.** Set `version` in `_meta.lua` to the release's number (`0.4.0`) and push a
matching `plugin-v0.4.0` tag: CI builds the zip and attaches it to a GitHub release, which is
what the updater looks for. A tag that does not match `_meta.lua` is refused, so the version a
device reports is always the release's. Afterwards, set `develop`'s `_meta.lua` to the next
release's number with `-beta` (`0.4.1-beta`, or `0.5.0-beta` for something a reader will
notice as new) in the first change that touches the plugin.
