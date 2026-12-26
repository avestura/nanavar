# ADR 001 · Host FastDownload in a WPF application

**Accepted · 2026-12-26**

## Context

The upstream project is a .NET 8 executable with internal range workers, hash verification, compression, sparse I/O, Azure coordination and a Kestrel chunk server. Its CLI startup also owns console, cancellation and logging state. Nanavar needs concurrent transfers and immediate access to their counters.

## Decision

Use .NET 10 WPF with Fluent controls and a small set of shared styles. Keep the original source tree and reference its project from `Nanavar.Core`. Limit access to the internal commands to the host and existing upstream tests. For desktop publishing, `NanavarHost=true` builds the upstream project as a library. The upstream CLI retains its own entry point for standalone builds.

The host creates fresh arguments, statistics, cancellation scopes and HTTP client settings per job. It calls `DownloadCommand.ExecuteAsync` and `UploadCommand.ExecuteAsync` directly. Correlation state flows with each asynchronous invocation. The desktop reads immutable progress samples on its dispatcher. Builds use Microsoft's public BuildXL feeds with the original pinned BuildXL versions.

## Consequences

There is no external process per transfer, terminal parsing or dependency on an installed CLI. The host shares the engine's block formats, memory use and failure modes. A new upstream revision needs both test suites. Explicit CLI AOT builds can use the existing performance property. Desktop packaging uses normal managed code so WPF and dynamic localization work.
