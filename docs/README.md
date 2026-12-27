# Nanavar engineering notes

The desktop changes extend FastDownload revision [56ba3d9](https://github.com/microsoft/FastDownload/commit/56ba3d9). The original [command reference](fastdownload-cli.md) documents upstream CLI options. Desktop defaults are tracked below.

## Architecture decisions

| ADR | Decision | Status |
| --- | --- | --- |
| [001](adr/001-in-process-engine.md) | Host FastDownload directly from WPF | Accepted |
| [002](adr/002-recovery-and-scheduling.md) | Persist queue state and validate completed ranges | Accepted |
| [003](adr/003-distribution.md) | Publish a Windows installer, ZIP and portable executable | Accepted |

## Implementation tracker

The [latest Windows x64 release](https://github.com/avestura/nanavar/releases/latest) includes the installer, desktop ZIP and portable EXE. The [Windows workflow](https://github.com/avestura/nanavar/actions/workflows/build.yml) tests the engine and packaged apps before publishing. The [desktop workstream](workstreams/desktop.md#verification) records verification and remaining checks.

| Workstream | Implemented | Verification still needed |
| --- | --- | --- |
| [Transfers](workstreams/transfers.md) | HTTP ranges, direct I/O, proxy, resume, Azure upload, manifests, sparse files, bandwidth and peers | Real Azure tenant, peer throughput on multiple PCs, Hyper-V mounting |
| [Library and queues](workstreams/library.md) | Batch input, lifecycle, scheduling, queue limits, filtering and tags | Physical suspend and wake |
| [Desktop and releases](workstreams/desktop.md) | WPF, English and Persian, themes, update checks, CI, installer and portable binary | Authenticode signing and additional accessibility checks |
| [Project website](workstreams/website.md) | English and Persian download pages, Boxy, screenshot previews and GitHub Pages deployment | Screen reader pass with NVDA or VoiceOver |

Each workstream specifies behavior, test evidence and remaining checks. Update both the summary and the relevant file when changing a default or completing a check. Browser integration is outside the first release.
