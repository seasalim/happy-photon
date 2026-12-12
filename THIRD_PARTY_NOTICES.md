# Third-Party Notices

Happy Photon is licensed under GPL-3.0-or-later. The dependencies listed here
remain under their own licenses. This notice describes the dependency versions
pinned by the committed package lock files.

## Direct managed dependencies

| Component | Locked version | License |
| --- | ---: | --- |
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent | 12.1.6 | MIT |
| Avalonia.Controls.ItemsRepeater | 12.0.0 | MIT |
| CommunityToolkit.Mvvm | 8.4.2 | MIT |
| Magick.NET-Q16-OpenMP-x64 (Windows/Linux), Magick.NET-Q16-AnyCPU (macOS) | 15.1.2 | Apache-2.0 |
| MetadataExtractor | 2.9.3 | Apache-2.0 |
| Microsoft.Data.Sqlite | 10.0.16 | MIT |
| Microsoft.NET.ILLink.Tasks | 10.0.16 | MIT |
| SQLite | 3.54.1 | Public domain |
| SQLitePCLRaw.bundle_e_sqlite3 | 3.0.5 | Apache-2.0 |
| HappyPhoton.LibRaw.Native | 0.22.3.13 | GPL-3.0-or-later; bundled components retain their own terms |

The canonical Apache-2.0 text is distributed in
[`licenses/Apache-2.0.txt`](licenses/Apache-2.0.txt). MIT notices are retained
through package metadata and the component-specific notices below. The release
dependency manifest enumerates transitive packages and their locked versions.

## Lensfun database

Happy Photon includes a Lensfun database snapshot from upstream git master at
commit `698cc51`. The database is copyright its individual contributors and is
licensed under Creative Commons Attribution-ShareAlike 3.0 Unported. The
complete license text is distributed with the snapshot as
[`data/lensfun/COPYING.CC_BY-SA_3.0`](data/lensfun/COPYING.CC_BY-SA_3.0).

Only the database data is included. Happy Photon does not include or link the
Lensfun library.

## Nikon lens identity data

Happy Photon includes factual Nikon maker-note lens identifiers and model names
transcribed from ExifTool's published tag documentation. The source URL, retrieval
date, and content hashes are recorded in
[`data/lens-ids/nikon.provenance.json`](data/lens-ids/nikon.provenance.json).
No ExifTool source code or executable code is included or used.

## Magick.NET and ImageMagick

Happy Photon uses Magick.NET 15.1.2, copyright Dirk Lemstra, under
Apache-2.0. Windows/Linux x64 use `Magick.NET-Q16-OpenMP-x64`; macOS uses
`Magick.NET-Q16-AnyCPU`. Both packages embed ImageMagick and supporting codecs.
Windows also ships the OpenMP package's Microsoft `vcomp140.dll` app-local,
shared by ImageMagick and LibRaw. See
[`licenses/Microsoft-OpenMP-Notice.md`](licenses/Microsoft-OpenMP-Notice.md).

The complete notice shipped by the exact NuGet package—including the
ImageMagick license and notices for bundled codec libraries—is preserved
verbatim in
[`licenses/Magick.NET-Notice.txt`](licenses/Magick.NET-Notice.txt). Source and
binary release archives must include that file.

## Happy Photon LibRaw native package

`HappyPhoton.LibRaw.Native` 0.22.3.13 supplies the Happy Photon bridge and
LibRaw 0.22.3 runtimes selected by NuGet for Windows x64, Linux x64, and Apple
Silicon macOS. The package was built from the audited sources and provenance
recorded in [`licenses/LibRaw-runtime-audit.md`](licenses/LibRaw-runtime-audit.md).

LibRaw declares `LGPL-2.1-only OR CDDL-1.0`. Happy Photon selects
**LGPL-2.1-only** as its redistribution basis. The LGPL text is in
[`licenses/LGPL-2.1.txt`](licenses/LGPL-2.1.txt), and upstream copyright and
acknowledgement terms are in
[`licenses/LibRaw-COPYRIGHT.txt`](licenses/LibRaw-COPYRIGHT.txt).

The corresponding unmodified LibRaw source is available from the
[LibRaw 0.22.3 source tag](https://github.com/LibRaw/LibRaw/tree/0.22.3).
Every binary release must retain a durable corresponding-source path or
written offer appropriate to the selected LGPL terms.

The native package also contains supporting native libraries. The exact
Platform files, versions, package/source hashes, and binary hashes are recorded
in
[`licenses/LibRaw-runtime-audit.md`](licenses/LibRaw-runtime-audit.md).
The bundled components are libjpeg-turbo 3.2.0
([notice](licenses/libjpeg-turbo-3.2.0.txt)), Little CMS 2.19.1
([notice](licenses/Little-CMS-MIT.txt)), and zlib 1.3.2
([notice](licenses/zlib-1.3.2.txt)) on Windows and Linux; the Apple
Silicon runtime links JPEG statically and uses system zlib, so it bundles
only the bridge and LibRaw. Each notice is a verbatim copy of the text
produced by the audited build.

Linux links the system `libgomp.so.1` rather than redistributing it, so
no libgomp binary ships. It is required for all image decoding, including JPEG;
without it ImageMagick and LibRaw cannot load. The GPLv3 and GCC Runtime Library Exception
texts are retained because the native package declares
`GPL-3.0-or-later` as its own license expression. The former Sdcb managed
wrapper notice was removed with the wrapper because no copied Sdcb code
remains.

## MetadataExtractor and XmpCore

Happy Photon uses MetadataExtractor 2.9.3, copyright Drew Noakes 2002-2026,
under Apache-2.0 (text in [`licenses/Apache-2.0.txt`](licenses/Apache-2.0.txt))
to read EXIF tags that the decode libraries do not surface. Its transitive
dependency XmpCore 6.1.10.1 is a .NET port of Adobe's XMP SDK under the Adobe
BSD license, preserved in
[`licenses/XmpCore-BSD.txt`](licenses/XmpCore-BSD.txt).

## SQLite

Microsoft.Data.Sqlite uses SQLite 3.54.1 through SQLitePCLRaw. SQLite is
dedicated to the public domain. Managed wrappers and bundled native packaging
remain under the licenses declared by their respective NuGet packages.

## Release requirement

`LICENSE`, `THIRD_PARTY_NOTICES.md`, and the complete `licenses/` directory
must ship in every source and binary artifact. Generated dependency manifests
support this notice but do not replace it.
