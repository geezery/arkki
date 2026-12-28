# Releasing Arkki

A release is a tag. GitHub Actions does the rest: it builds and tests the tagged source on Linux with
every external validator, packs `Arkki.Pdf`, `Arkki.Pdf.Signing` and `Arkki.Pdf.Invoicing` with the tag's version, attests
their provenance, publishes them on [Releases](https://github.com/geezery/arkki/releases) and pushes
them to [nuget.org](https://www.nuget.org/packages/Arkki.Pdf).
Before publishing, it installs the packed files in a fresh console project and creates and verifies a signed PDF
and an e-invoice.

## Before the first release: trust on nuget.org

The workflow pushes with nuget.org's [Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing):
nuget.org trusts this repository's release workflow, and each run gets a key that lasts an hour.
No long-lived key is stored anywhere. Only the owner of the nuget.org account can set it up. Once:

1. Sign in at <https://www.nuget.org>, open **Trusted Publishing** in the user menu and create a
   policy: repository owner `geezery`, repository `arkki`, workflow file `release.yml`, and no
   environment.
2. Save the nuget.org user name (the profile name, not the e-mail address) as the repository
   variable `NUGET_USER`:

   ```sh
   gh variable set NUGET_USER --repo geezery/arkki --body "<user name>"
   ```

Without the variable the release workflow still builds, attests and publishes the GitHub release,
and ends with a warning that nothing was pushed to nuget.org. Set it and run the workflow again for
the same tag (see below) to push the packages.

When a release fails at *Sign in to nuget.org*, the policy no longer matches: check its repository
and workflow file name on nuget.org.

## Make a release

1. Write the release's section in `CHANGELOG.md` (`## [1.0.0] - 2026-12-01`) and its link at the bottom.
   The workflow refuses a tag whose version has no section.
2. Set the same version in `Directory.Build.props` (`<Version>`), so local builds agree with the tag.
3. If the release adds, changes or removes a feature or a limit, fix `README.md`, `docs/wiki/`,
   `site/index.html` and `site/llms.txt`. The homepage names the current version in its hero badge
   and in `llms.txt`.
4. Commit, push, wait for CI to pass on `main`, then tag:

   ```sh
   git pull
   git tag v1.0.0
   git push origin v1.0.0
   ```

Then watch **Actions → Release**. It takes a few minutes. A version with a suffix (`v1.0.0-rc.1`)
becomes a pre-release on GitHub and a prerelease package on nuget.org.

5. Once nuget.org lists the new version, move the API baseline to it: set
   `<PackageValidationBaselineVersion>` in `Directory.Build.props` to the version just released, then
   commit and push. Do this after a stable release only, not after a release candidate, and never
   before the tag: the workflow refuses a release whose baseline is its own version.

## The API check

`dotnet pack` compares the public API of the three packages with the baseline release, which it downloads
from nuget.org (the .NET SDK's package validation). A public member that went away, was renamed or
changed its signature fails the pack in CI and in the release workflow, so a break cannot ship in a
minor or patch version by accident. New members pass.

- A finding is fixed in the code: put the old member back, or add an overload or an init-only
  property instead of changing a signature.
- A major version breaks on purpose. Generate the list of its breaks once with
  `dotnet pack src/Arkki.Pdf -c Release -p:ApiCompatGenerateSuppressionFile=true`, review the
  `CompatibilitySuppressions.xml` it writes, and commit it; delete the file when the baseline moves
  to that major version.

## Numbering

Arkki uses [semantic versioning](https://semver.org/):

- `v1.0.1`: fixes only
- `v1.1.0`: new features, nothing existing breaks (the API check holds this)
- `v2.0.0`: a public API changed or went away
- `v1.1.0-rc.1`: a release candidate of 1.1.0

## If something goes wrong

- **The workflow fails in Version:** the tag is not a version, `CHANGELOG.md` has no section for it, or
  the API baseline is missing or is the release's own version.
  Fix it on `main`, delete the tag (`git push origin :v1.0.0`, `git tag -d v1.0.0`) and tag again.
- **The workflow fails in Pack with `CP0002` or another `CP` error:** the public API broke since the
  baseline release. See *The API check* above.
- **Build it again for the same tag:** Actions → Release → *Run workflow*, and enter the tag. The files
  on the existing GitHub release are replaced, and packages already on nuget.org are skipped.
- **A broken release went out:** nuget.org never lets a version be replaced. Unlist it on nuget.org
  (*Manage package → Listing*), fix the problem and tag the next version.

## Verify a release

```sh
gh attestation verify Arkki.Pdf.1.0.0.nupkg --repo geezery/arkki
sha256sum -c Arkki.Pdf.1.0.0.nupkg.sha256
```
