# WS3 · Windows interface, localization and delivery

**Status** Implemented. Publication is gated by Windows package tests.

## Interface contract

- The Windows 11 shell has search, queue and tag navigation, a live transfer list and aggregate upload and download rates. The graph uses recent samples from the current session.
- Windows manages the title bar, resizing and snapping. WPF Fluent supplies control styles and the Windows accent. File icons come from a cached shell lookup by extension. The lookup never opens the download.
- Select the ellipsis or right-click a row to open its menu. Menu labels use the interface font. Each glyph uses its own icon font.
- Active transfers refresh every 150 ms. Progress bars interpolate between measured values when Windows animations are enabled. Pausing discards in-flight progress and shows the recoverable byte count.
- Runtime language selection supports English and Persian. The Persian layout mirrors navigation and form controls. Paths, ports, URLs and numeric speed units keep their reading order. Add a row to `desktop/Nanavar/Strings.txt` for each string using the format `key|English|Persian`.
- The theme follows Windows by default. The sidebar toggles light and dark. Settings restores system mode.
- **Ctrl+N** opens a new download, **Ctrl+V** reviews pasted links and **Ctrl+F** focuses search. The clipboard is read on explicit request only.

## Release contract

The Windows workflow runs on main, pull requests, manual runs and version tags. It tests FastDownload, creates three distributions, runs the desktop tests against the installed and portable builds and uploads six assets. A push of a stable version tag such as `v0.1.0` also creates a release. The tag supplies the assembly version. An ordinary branch push has no release side effect.

Desktop builds store data under local application data. Portable builds write beside the executable. A second process cannot open the same library. A manual update check or the optional startup check compares the stable GitHub release with the current version. Users can review the release in their browser.

## Verification

- [x] WPF window test renders empty and populated views and each transfer tab in both directions. Set `NANAVAR_PREVIEWS` to a private output folder to save PNGs of the test fixtures.
- [x] Open and close the transfer menu in English and Persian. Validate menu label fonts, text, reading direction and progress bar updates.
- [x] The published executable is tested in isolation against a local HTTP server. Compare output bytes and verify the terminal state.
- [x] The build produces SHA-256 files for the installer, desktop ZIP and portable EXE.
- [x] A loopback download through the MSI payload matches the source file byte for byte.
- [x] Verify the live update check after publishing v0.1.0. The checker offered the release to version 0.0.9 and reported 0.1.0 as current.
- [x] Download the three public v0.1.0 packages and their checksums. All six files matched the GitHub asset digests. The ZIP and extracted MSI contained the same 617 files with identical bytes.
- [x] Rerun all 29 desktop tests with the downloaded portable EXE and MSI payload. In a separate run, the portable build used its adjacent library and completed a scheduled HTTPS batch in Persian dark mode.
- [ ] Verify high DPI, narrator behavior, assistive keyboard navigation and display scaling on additional Windows devices.
- [ ] Add Authenticode signing when the project has a signing identity.
