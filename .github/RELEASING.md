# Docker image releases

## Prepare a stable release

For both release modes, first open a version update PR **against `main`**.
Update `FEATBIT_VERSION` in `.env` and the installation tag in `README.md`.
The examples below use `6.1.5` as the previous stable tag and `6.1.6` as the
new version.

### Full release

Use this when everything on `main` is ready to ship.

1. If the previous release was selective, verify that `main` includes all
   previously shipped fixes. Compare file contents because cherry-picked
   commits have different SHAs.
2. Once the version PR has merged, run `git fetch origin main`. Create the
   release branch at the version PR's commit on `main` with
   `git switch -c v6.1.6 <version-commit-sha>`.

### Selective release

Use this when some changes on `main` must stay out of the release.

1. Create the release branch `v6.1.6` from the previous stable tag `6.1.5`
   with `git switch -c v6.1.6 refs/tags/6.1.5`.
2. Apply each selected commit from `main` in dependency order with
   `git cherry-pick -x <commit-sha>`. Include any required deployment or
   database changes.
3. Once the version PR has merged, run `git fetch origin main` and apply its
   commit on `main` last with `git cherry-pick -x <version-commit-sha>`.

Use `-x` for every cherry-pick so the commit message records the original SHA
from `main`. After resolving a conflict, verify that the message includes
`(cherry picked from commit <original-sha>)` and add it if missing.

### Verify and tag either release

1. Review `git diff 6.1.5..HEAD` against the intended release scope and run
   the relevant builds and tests. If a fix is needed, merge it into `main`
   first. For a full release, check any intervening changes before
   fast-forwarding to the fix on `main`.
   For a selective release, use `git cherry-pick -x <fix-sha>`. Repeat the checks.
2. Push the release branch, then create and push the numeric Git tag `6.1.6`
   at the tested tip of `v6.1.6`.
   The tag must match `FEATBIT_VERSION`. Do not move published tags.

## Build versioned images

1. Dispatch **Publish Docker Images** from the release tag:

   ```sh
   gh workflow run publish-docker-images.yml --ref 6.1.6 -f version=6.1.6
   ```

   The workflow checks the source commit and `.env` (when present), rejects existing version
   images, and builds UI, API, control-plane, and ELS for amd64 and arm64. It never updates
   `latest`. Authentication/network errors are failures, not evidence that a tag
   is available. Avoid other publishers writing the same tags concurrently;
   workflow checks are not a registry-level immutable-tag policy.
2. Keep the successful run ID and its four `release-image-*` artifacts. Each
   records the version, source commit, run ID, and multi-platform image digest.
3. Validate a fresh installation and an upgrade with retained data, using these
   exact images and the release tag's deployment files. Check tag digests against
   the artifacts. Build success alone does not establish installation/upgrade success.

## Promote a stable release

After validation, dispatch **Promote Docker Images to Latest** from the same tag:

```sh
gh workflow run promote-docker-images.yml --ref 6.1.6 \
  -f version=6.1.6 -f build-run-id=123456789
```

This is the maintainer's explicit confirmation that the selected run was tested.
Use the existing `Production` environment's approval controls if configured.
Promotion accepts only stable versions and a successful build run for the same
tag/commit. It downloads that run's records, checks all four current version
digests and both platforms before any write, then copies each recorded digest
to `latest` without building. Promotions are serialized. Each updated digest is
verified, and `promotion.json` records previous digests and per-image results.

After successful promotion, publish the GitHub Release for the same tag.
The version update is already on `main`. Do not merge the release branch back
into `main`.

Preview releases use only the build workflow and are published as GitHub
Pre-releases. They do not update `latest`.

## Failure recovery and workflow availability

- Multi-image promotion is not atomic. On failure, inspect `promotion.json` from
  the run artifact and the live registry. An unverified image may already have
  changed. Rerun promotion with the same build run ID to complete it, or manually
  restore `latest` from the recorded `previous_latest` digests with
  `docker buildx imagetools create --tag featbit/APP:latest featbit/APP@sha256:...`.
  Preserve the original failure record: a retry captures its own starting state.
- After a partial build, use GitHub's **Re-run failed jobs**, which preserves
  successful matrix jobs. Each retried job also refuses to overwrite its image;
  a job that pushed an image but failed before saving its record cannot simply
  rebuild it. Do not rerun the entire build to overwrite published
  images. If recovery requires changing code or rebuilding an already published
  image, prepare a new release version.
- Build records expire after 90 days (or the repository's shorter retention
  limit). Archive them for long-term audit. This automated promotion requires
  the original run artifacts and fails closed when they are unavailable.
- GitHub requires dispatchable workflows to exist on the default branch. Before
  the first use, register/sync the new workflow on main as well; dispatch using
  `--ref` with the release tag so that tag's workflow and service matrix run.
  This main-branch configuration uses the v6 service matrix, including control-plane
  instead of DA. The version numbers above illustrate the commands; do not apply
  this service matrix to a v5 release.
- The new workflow must be included in the release tag itself. The existing
  `5.4.9` tag does not contain these workflows and cannot use this procedure.

Local checks (no registry writes):

```sh
python -m unittest discover -s .github/scripts -p 'test_*.py'
actionlint .github/workflows/publish-docker-images.yml .github/workflows/promote-docker-images.yml
```
