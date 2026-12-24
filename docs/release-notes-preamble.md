Happy Photon is a focused, open-source photo workflow for RAW and JPEG
shoots. This is pre-1.0 software: keep backups and verify the formats and
cameras important to your work.

## Install

- **Windows x64** — Install
  [Happy Photon from the Microsoft Store](https://apps.microsoft.com/detail/9N45WWF08BP8).
  The Microsoft-signed Store package requires Windows 10 build 19041 or later
  and updates automatically. For manual updates, extract the entire `win-x64`
  ZIP and run `HappyPhoton.exe`. The ZIP is unsigned, so Windows may warn
  about it or block it under system policy.
- **Linux x64** — Both downloads need the GNU OpenMP runtime (`libgomp.so.1`)
  to open images, including JPEGs. Make the AppImage executable and run it,
  or extract the `linux-x64` archive and run `HappyPhoton`.
  The AppImage runtime is statically linked, so no `libfuse2` package is
  needed. On a system without FUSE, use `--appimage-extract-and-run`.
- **macOS** — Download the `osx-arm64` ZIP on an Apple Silicon Mac running
  macOS 14 or later. Open the ZIP if Safari hasn’t unpacked it automatically.
  Open **Happy Photon.app** and optionally move it to Applications.
  Tagged Mac artifacts are Developer ID signed and notarized.

Checksums remain available in `SHA256SUMS.txt` for people who want to verify a
download manually. All platform archives contain the GPL license,
trademark policy, dependency inventory, and third-party notices.

## Known limitations

- Camera and RAW compatibility varies by platform and capture mode.
- HEIC/HEIF decoding uses the bundled codec; some variants may not decode.
- Linux desktop integration is limited to the AppImage's desktop entry and
  icon.

## Privacy and original-file safety

Happy Photon has no account, subscription, product telemetry, or advertising.
Original image files are never modified.

The generated changes section follows this release-specific guidance.
