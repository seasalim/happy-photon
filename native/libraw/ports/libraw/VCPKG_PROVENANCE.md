# vcpkg provenance

This overlay was adapted from `microsoft/vcpkg` at commit
`c4d9956c0c10a4742840a5e7d93efa2e0015c865` for LibRaw 0.22.3. The adjacent
`VCPKG_LICENSE.txt` contains vcpkg's MIT license.

Distributable builds use the LibRaw-hosted `LibRaw-0.22.3.tar.gz` archive,
SHA-512
`69d463ffc896b7226807a9e926308dba1c0579e4e9bc759ceabba39eb5bdfe98091a4a7402b992b754fdc7a232bdfc2d4b1bae863fe7a689da8d019e5ae2e4f0`.
Jasper is disabled on every target. LCMS and vcpkg zlib are Windows/Linux-only;
macOS uses the SDK zlib and statically links libjpeg-turbo.
