# Releasing

## Branches

- **`develop`** is where work lands. It is GitHub's default branch, so a pull request (Dependabot's included) targets it unless told otherwise. A feature or fix branch starts from it.
- **`master`** is what has been released. It moves only in a release, and is what the pi runs between tests.

## Versions

Every build carries a [SemVer](https://semver.org) version worked out from git by `tools/version.sh`, following MinVer's rules (with `beta` where MinVer says `alpha`):

| The commit built | Its version |
|---|---|
| A release tag, `v1.2.0` | `1.2.0+2a90984` |
| 7 commits after `v1.2.0` (develop, a branch) | `1.2.1-beta.0.7+2a90984` |
| 2 commits after a pre-release tag, `v1.3.0-rc.1` | `1.3.0-rc.1.2+2a90984` |
| Before the first release tag | `0.0.0-beta.0.<commits>+<commit>` |

The part after `+` is the commit, and `.dirty` after it marks a build of uncommitted changes (the account menu says `modified`). Only tags shaped `v<major>.<minor>.<patch>` count; the KOReader plugin's `plugin-v*` tags are its own, with their own versions and test builds (`readingtracker.koplugin/README.md`, Versions).

The version is stamped into every image when it is built. The compose files pass `RT_VERSION` to each build as its `InformationalVersion` argument, which MSBuild reads from the environment, and each Dockerfile labels its image `org.opencontainers.image.version` with it. `tools/dev/up.sh` sets it; on the pi, the deploy does (docs/deployment.md). A build nobody stamped, `dotnet run` or the tests, is `0.0.0-dev`. An image is never unstamped: each Dockerfile refuses to build without a version, the local compose file gives `0.0.0-dev` when `RT_VERSION` is not set, and the pi's gives nothing, so a pi build that skipped `tools/version.sh` stops rather than shipping images that say `0.0.0-dev`.

Where to read it:

- **The app:** the foot of the account menu, `v1.2.0 · 2a90984`.
- **A service:** `/health` answers `{"status":"Healthy","version":"1.2.0+2a90984"}`. Through the front door that is the Gateway's: `curl https://<funnel host>/health`.
- **An image:** `docker inspect -f '{{index .Config.Labels "org.opencontainers.image.version"}}' <image>`.

## Cutting a release

1. Open a pull request from `develop` into `master`, titled `Release v1.2.0`, and merge it with a merge commit.
2. Tag that merge commit and push the tag:

   ```bash
   git fetch origin
   git tag -a v1.2.0 origin/master -m "v1.2.0"
   git push origin v1.2.0
   ```

3. The owner runs this one: `.claude/hooks/guard-git.mjs` stops an agent's push to `develop`. Bring `master` back into `develop`, so `develop` counts its versions from the new tag. If nothing has landed on `develop` since step 1 this is a fast-forward:

   ```bash
   git push origin origin/master:develop
   ```

   If something has, merge `master` into `develop` in a pull request instead, **with a merge commit**. A squash or a rebase leaves the release's merge commit, and so its tag, out of `develop`'s history, and `develop` would go on counting from the release before, below the version that shipped. Step 1's merge commit is there for the same reason.
4. Deploy `master` to the pi (docs/deployment.md). The account menu then says `v1.2.0`.

Choose the number by what changed since the last release: the patch for fixes only, the minor for anything a reader would notice as new, the major for a change that breaks something existing (the KOReader plugin's API, an export format).

A release candidate to try on the pi first is a tag on `develop`, `v1.2.0-rc.1`, deployed as any branch is.
