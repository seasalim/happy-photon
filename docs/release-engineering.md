# Release engineering

Happy Photon has two coordinated release paths:

- A manual `Release` workflow run builds Windows/Linux archives, a Linux
  AppImage, and an ad-hoc-signed Mac archive for private inspection. A final
  version also produces an unsigned Microsoft Store MSIX as a separate private
  workflow artifact. Manual runs never create a GitHub Release.
- A pushed `v*` tag builds platform-native artifacts and creates a draft
  GitHub Release for Windows, macOS, and Linux. Tagged Mac builds must be Developer ID
  signed and notarized. For a final tag, Windows is distributed through the
  Microsoft Store by default: the workflow retains the unsigned MSIX privately
  for manual Partner Center upload and publishes an unsigned Windows x64 ZIP
  on GitHub as a direct-download fallback with manual updates.

Every release artifact includes `LICENSE`, `TRADEMARKS.md`,
`THIRD_PARTY_NOTICES.md`, the `licenses/` bundle, and a generated
`DEPENDENCIES.json`. The assembly job generates `SHA256SUMS.txt` only for the
public GitHub assets. When the repository is public, it also creates GitHub
build-provenance attestations for those assets. Partner Center is the source
of the Microsoft-signed Windows package.

The Windows ZIP uses the same source revision and version as the Store MSIX.
It is self-contained: extract the complete archive and run `HappyPhoton.exe`.
`scripts/package-windows-zip.ps1` writes it at maximum deflate.
It does not inherit Microsoft's Store signature and may trigger Windows trust
warnings or be blocked by system policy. Keep the Store as the recommended
website download and link to GitHub Releases for the fallback. Older releases
may not include a Windows ZIP.

macOS packaging keeps Mach-O files under `Contents/MacOS` and relocates every
other publish-output file to `Contents/Resources`, preserving relative paths.
Before signing, packaging verifies that `Contents/MacOS` contains exactly the
Mach-O path set captured before relocation and no directories. It also verifies
that `Contents/Resources/data` exists and every immediate data directory is
non-empty, with both `data/lensfun` and `data/lens-ids` required by their
runtime consumers. Bundled data resolves from `Contents/Resources` when the
application base directory is structurally `Contents/MacOS`; Windows, Linux,
and unbundled macOS builds continue to resolve it next to the binary.

The Linux job wraps its retained `linux-x64` publish output in both the
reproducible tar archive and an AppImage. `scripts/package-linux-archive.sh`
writes the archive as `.tar.xz` with single-threaded `xz -9` (multi-threaded xz
output depends on the thread count); releases before 0.3.4 shipped `.tar.gz`,
and the site resolves either name. CI builds the archive twice and fails
unless both copies are identical. AppImage packaging pins appimagetool
1.9.1 and type-2 runtime 20251108; both downloads use fixed release tags and
committed SHA-256 checks before execution. The runtime is supplied explicitly
because appimagetool otherwise downloads its latest runtime. Unlike the Linux
tar, the AppImage is not claimed to be byte-reproducible (decision recorded
2026-08-27). Its checksums and build-provenance attestation are its integrity
story.

## Build identity

The release workflow's `prepare` job checks out the requested source and
resolves the full revision plus its commit timestamp once. The timestamp is
normalized to UTC. Windows ZIP, Windows MSIX, and Linux publish receive those
shared values as `SourceRevisionId`, `SourceRevision`, and `BuildTimestampUtc`;
the macOS job passes the same values through
`HAPPY_PHOTON_SOURCE_REVISION` and `HAPPY_PHOTON_BUILD_TIMESTAMP` to
`scripts/package-macos.sh`.

This makes all artifacts from one workflow identify the same source. The
commit timestamp, rather than workflow wall-clock time, also preserves the
deterministic Linux archive design when the same commit is rebuilt. Ordinary
local builds and CI tests intentionally remain unstamped.

CI resolves the revision and commit timestamp once per platform job before its
retained publish. The earlier build and `dotnet test --no-build` use unstamped
inputs, so the stamped publish may recompile the application project. This is
expected.

Release versions may be final (`0.1.0`) or include a prerelease suffix
(`0.2.0-beta.1`). Caller-supplied SemVer build metadata such as `0.1.0+local`
is rejected because the SDK appends the source revision to the assembly's
informational version.

## Trimming and the packaged self-check

All four publish profiles trim in partial mode: the framework, Avalonia and
other trimmable assemblies are trimmed, while the app assembly and untrimmed
packages stay whole. `JsonSerializerIsReflectionEnabledByDefault=true` keeps
the app's reflection-based JSON working (trimming turns it off by default).
All four profiles set `PublishReadyToRunComposite=true` explicitly, so the
framework and app compile into one composite ReadyToRun image in every package,
the Store layout included; none relies on the SDK default, which is off for the
Store layout. The Store profile also leaves out the runtime's
debugger and dump files (`createdump.exe`, `mscordbi.dll`, `mscordaccore*.dll`,
`Microsoft.DiaSymReader.Native.amd64.dll`), which the single-file builds never
carried; the MSIX script rejects a package that contains one. The two Windows layouts share
`obj/Release/net10.0/win-x64/R2R`; the MSIX and startup scripts clear it before
publishing the Store layout, because component stubs left there by the
single-file publish would ship without their composite image and fail fast at
launch.

Trimming failures appear only at run time, so `HappyPhoton --self-check <folder>`
qualifies each published build. It runs before the single-instance guard and
before Avalonia, shows no window, and works only on copies of one RAW and one
JPEG in a temporary root. It exercises edit-settings and catalog JSON, app
settings, built-in looks, metadata, RAW and JPEG decode, a render, a JPEG
export, an XMP sidecar write and read, and a backup with verification, then
prints `self-check: ok (<n> steps)` (exit 0), `self-check: FAIL <step>: …`
(exit 1) or a usage line (exit 2). The Windows executable is a GUI-subsystem
app and prints only to redirected output. `scripts/run-self-check.ps1` runs it
against the CC0 fixtures; CI runs it on every platform build and the Store
payload, and the release workflow on every package. Limits: it reads sources
under the background-read rule (unknown availability passes, so off Windows a
cloud placeholder is not detected); the fixtures exercise neither XmpCore,
Adobe camera profiles nor the MetadataExtractor RAW supplement; a watchdog
timeout leaves its temporary folder behind.
UI paths on a trimmed build are covered by the startup harness reaching a
populated grid and by the clean-machine checks below.

Expected trim warnings are the reflection-JSON IL2026 set and IL2104 for
`Avalonia.DesignerSupport`; any other is a defect.

## Build SDK and bundled runtime

The packages are self-contained, so the SDK that builds them chooses the bundled
.NET runtime. `global.json` keeps builds on the newest installed 10.0 SDK at or
above its floor (`rollForward: latestFeature`) and never on a later major. The
CLI looks for the file from the working directory upward, so run build and
packaging commands, `scripts/package-macos.sh` included, from inside the
checkout, as CI and the release workflow do; started elsewhere, they use the
newest installed SDK. Without the file, hosted runners build on their newest
preinstalled SDK, which can bundle an older 10.0 runtime than the one
`setup-dotnet` `10.0.x` installs.
Raise the floor when a release must not ship below a given runtime; the
self-check's `self-check: runtime` line shows what a package carries.
Its `self-check: sqlite` line shows the bundled SQLite engine.

## ImageMagick packages and native prerequisites

`MagickFlavor` selects `Magick.NET-Q16-OpenMP-x64` 15.1.2 for win-x64 and
linux-x64, and `Magick.NET-Q16-AnyCPU` for osx-arm64. Without a RID it follows
the host: OpenMP on x64 Windows/Linux, AnyCPU otherwise. Use
`-p:MagickFlavor=AnyCPU` or `-p:MagickFlavor=OpenMP-x64` for build-time A/B checks.
The app and both test projects use `packages.lock.json` for OpenMP and
`packages.AnyCPU.lock.json` for AnyCPU. Refresh either family with the matching
override; CI's existing locked solution and RID restores require no changes.

Each publish includes exactly one RID-specific Magick native. Windows includes
its package's `vcomp140.dll` app-local (also used by LibRaw), including in the
single-file bundle. Validate the resulting MSIX with WACK at release qualification.
Linux requires system `libgomp.so.1` for **all image decoding**, including JPEG,
not only RAW: without it ImageMagick cannot load. The AppImage does not bundle it.
macOS keeps the AnyCPU arm64 native and has no OpenMP runtime dependency.

## Vulnerable packages

The `Vulnerable packages` workflow runs every Monday and on demand. It restores
each committed lock graph in locked mode (the solution in both Magick flavours,
the app for each RID, the LibRaw smoke project) and runs
`scripts/check-vulnerable-packages.ps1`, which fails and lists any package with
a NuGet advisory of any severity. Before starting a release, read its latest run
on `main` (Actions, then its summary); a red run needs a package fix or a
recorded decision first. Ordinary CI never fails on an advisory.

The release workflow's `prepare` job restores the solution and app graphs with
NU1903 and NU1904 (high and critical advisories) as errors, so such a release
stops before packaging. NuGet audit covers NuGet advisories only, not the
bundled ImageMagick, .NET runtime or LibRaw.

## Repository variables

Set these non-secret repository variables:

- `MACOS_SIGNING_ENABLED=true` before pushing any release tag.

## Repository secrets

For Apple Developer ID signing and App Store Connect API-key notarization:

- `APPLE_DEVELOPER_ID_CERTIFICATE_P12_BASE64`
- `APPLE_DEVELOPER_ID_CERTIFICATE_PASSWORD`
- `APPLE_DEVELOPER_ID_APPLICATION`
- `APPLE_NOTARY_KEY_ID`
- `APPLE_NOTARY_ISSUER_ID`
- `APPLE_NOTARY_KEY_P8_BASE64`

The certificate and API key are decoded only into the hosted runner's
temporary directory. The workflow uses a temporary keychain and deletes it
even when the job fails.

Developer ID signing enables Apple's hardened runtime. Because Happy Photon is
published as a self-contained .NET single-file app rather than Native AOT, the
outer app signature must include the `com.apple.security.cs.allow-jit`
entitlement from `Platforms/macOS/HappyPhoton.entitlements`. Without it,
Gatekeeper can accept the notarized bundle while CoreCLR still fails at launch.

## LibRaw native candidates

The manual-only `build-libraw.yml` workflow builds audited LibRaw and bridge
candidates; it never commits or integrates them. GitHub dispatch requires the
same-path no-op placeholder on the default branch. Run the build branch's
full workflow explicitly:

```bash
gh workflow run build-libraw.yml --ref <build branch>
```

The checkout and provenance retain the exact feature-branch commit. Candidate
version `0.22.3.N` takes `N` from the immutable `github.run_number`, so every
dispatch consumes its revision whether it succeeds or fails. Attempts other
than 1 are rejected; use a fresh dispatch instead of rerunning. Preflight also
rejects an existing committed package or candidate artifact with that version.
Version `0.22.3.0` is reserved for developer-local builds and is never a
distributable candidate.

The run uploads the isolated `baseline-0211-{rid}` logs and, after successful
gates, `libraw-{rid}-{version}` directories containing `runtime/`,
`validation/`, `performance/`, licenses, staging inventory, build options, and
`provenance.json`. A failed RID uploads the available validation/performance
files as `diagnostics-{rid}-{version}`. Assembly uploads
`libraw-candidate-{version}` with the multi-RID nupkg, combined native
provenance, and their SHA-256 summary.

Validation failures, native-test/sanitizer failures, contract mismatches, and
a repeatable native peak-memory increase above 10% are fatal. Elapsed changes
remain measured; a repeatable increase above 10% produces
`accepted-elapsed-flagged` without failing CI, and a maintainer must rule on
that flag during candidate review and again during release qualification.
Workflow artifacts are candidates, never releases: a maintainer downloads a
run's three RID sets and independently verifies contents, provenance, hashes,
and validation/performance evidence, and only after that review is the
package committed or integrated.

## Creating a candidate

Candidate and tagged packaging require the latest main-branch CI run for the
exact source commit to pass policy and all three platform verification jobs.
The release workflow records that CI run and reuses its qualification instead
of repeating the full suites; package validation and launch smoke tests remain.

1. Run CI on the intended commit and review all three platform jobs.
2. Run the `Release` workflow manually with the intended final version, such
   as `0.1.0`. Prerelease versions do not produce a Store MSIX.
3. Download and inspect both private artifacts: the combined dry run and
   `microsoft-store-msix-win-x64`. The Store artifact is retained for 14 days
   and is deliberately excluded from the combined artifact.
4. Verify the MSIX identity, version, dependency inventory, notices, and
   payload. If the reviewed source changed, run WACK again on the rebuilt
   package before submission.
5. Create and push an annotated `v*` tag for the reviewed commit.
6. Review the draft GitHub assets on clean machines, including checksums,
   Gatekeeper behavior, launch, import (including a RAW file, which proves
   the packaged native LibRaw runtime loads and decodes), edit, and export.
   Include the extracted Windows ZIP and its normal download trust behavior;
   Store MSIX validation alone does not qualify the ZIP.
7. Download the private MSIX from the tagged workflow run and upload that exact
   file manually to the Happy Photon submission in Partner Center. Complete
   the `runFullTrust` restricted-capability justification there.
8. Publish the GitHub draft and submit the Partner Center draft only after the
   release checklist passes.

Never treat the ad-hoc-signed manual Mac build as a public release.

## Starting the next development line

After the release is complete and its certified Microsoft Store version is live
on the website, optionally start the next development line in a separate commit.
Advance both `HappyPhoton.csproj` and the manual `Release` workflow default to
the same `<next-version>-dev.1` value. For this metadata-only change, verify the
resolved project version and matching workflow default, check the latest nightly
result, and run policy checks plus `ReleaseStampingTests` and the guard tests.
Do not repeat the full suite solely for a development version bump. Keep the
published tag and release assets unchanged.

## Microsoft Store package

Generate the committed Store assets after changing the application icon:

```powershell
./scripts/generate-windows-msix-assets.ps1
```

The generator preserves and verifies transparent icon corners, including the
`altform-unplated` target sizes the taskbar uses; the packager indexes them into
`resources.pri`, without which Windows draws the icon on a square accent plate. It also writes
`packaging/windows/StoreListing/AppTileIcon.png`; upload that file as the
300-by-300 **1:1 App tile icon** in the Partner Center Store listing so the
Store uses it instead of deriving a listing icon from the package.

Build and validate the x64 Store package with a final SemVer version:

```powershell
./scripts/package-windows-msix.ps1 -Version 0.1.0
```

The command publishes a self-contained multi-file Windows build, writes the
dependency inventory, stages the Store manifest and assets, and uses the
Windows SDK `MakeAppx.exe` tool to create and unpack-validate the package. Its
outputs are under `artifacts/windows-msix/`; they are not public release assets.
The retained MSIX is unsigned because Microsoft applies the public signature
after Store certification. It is a private workflow artifact and is not
attached to the GitHub Release. Partner Center submission remains manual. For
local testing, register the loose staged package or use an ephemeral
development certificate that is never committed.

Loose registration requires Windows Developer Mode or an equivalent sideloading
policy. After enabling it deliberately in Windows Settings, register the staged
layout for the current user:

```powershell
Add-AppxPackage -Register `
  (Resolve-Path artifacts/windows-msix/staging/AppxManifest.xml)
```

The loose package points directly at the staging directory. Close Happy Photon
and unregister it before rebuilding or deleting that directory:

```powershell
Get-AppxPackage -Name seasalim.HappyPhoton | Remove-AppxPackage
```

Do not enable Developer Mode automatically from a build script. A machine with
the default policy rejects unsigned loose registration with `0x80073CFF`; this
does not indicate a package validation failure.

Official references:

- [GitHub artifact attestations](https://docs.github.com/en/actions/how-tos/secure-your-work/use-artifact-attestations)
- [Apple notarization](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution)

## Website

GitHub Pages deploys the site from `site/` via `.github/workflows/pages.yml`
(`scripts/build-site.ps1` + `scripts/check-site.ps1`). README screenshots are
captured with `pwsh scripts/capture-readme-screenshots.ps1` using a temporary
catalog and CC0 test fixtures. The committed webp
screenshots under `site/assets/images/` are regenerated from
`docs/screenshots/` with `dotnet run --file scripts/generate-site-images.cs`
when a screenshot changes. The before/after photographs under
`site/assets/images/photos/` are rendered from the CC0 RAW fixtures in
`Tests/assets` through the app's export pipeline with
`dotnet run --file scripts/generate-site-photos.cs`; rerun it when the
render pipeline changes enough to alter them. Regenerate the social card with
`dotnet run --file scripts/generate-social-card.cs`. Pages builds never run the app.
Public images (README, site, social card, Store listing) show only the valley, canal and night-sky
fixtures, and only the Develop workspace.
Upload `packaging/windows/StoreListing/AppTileIcon.png` and the README screenshots to Partner Center at the next release.
