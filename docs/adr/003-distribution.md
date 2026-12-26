# ADR 003 · Package self-contained builds and check stable releases

**Accepted · 2026-12-26**

## Context

Nanavar needs a conventional desktop layout, a single-file portable version and a way to discover releases on GitHub.

## Decision

Publish Windows x64 twice from the same source. The ZIP contains the self-contained application and its dependencies. WiX packages that same directory as a machine-wide Windows Installer with a Start menu entry. The portable executable bundles native runtime libraries for extraction by .NET at startup. Its assembly metadata selects a writable adjacent data directory. Checksums cover the final assets.

CI validates both test suites, installs the MSI, tests the installed and portable apps against a loopback fixture and uninstalls the MSI. A pushed `vMAJOR.MINOR.PATCH` tag runs the release job after successful checks. The job uploads the tested assets to GitHub Releases. Only the release job receives write permission.

A manual or opt-in startup check queries the repository's latest stable release. The client compares numeric versions and directs the user to the release page. Source builds default to `avestura/nanavar`. CI embeds the building repository.

## Consequences

Users choose when to install. The app does not execute code from a release response. The single file is larger than a compressed archive. A first launch can take longer while the runtime initializes. Checksums detect file differences. Authenticode signing remains a separate distribution task.
