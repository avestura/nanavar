# ADR 002 · Own the queue and checkpoint lifecycle

**Accepted · 2026-12-26**

## Context

The original CLI downloads into a new file and deletes it on failure. Scheduling, pausing a single transfer and restarting the desktop require independent state and a way to keep trusted writes.

## Decision

A dispatcher-owned queue manager starts workers under per-queue and application limits. A worker retains its slot until all outstanding operations finish. Transfers write to a private file named with the job ID in the target directory. The final move refuses to overwrite an existing destination.

A session records a block only after every associated write succeeds. Duplicate offsets and sparse regions can fan out to several writes. Pause and failure drain the workers, then save completed block indexes, length, validator, segment size and local file timestamp. Resume rechecks these values against the current object and staging file. A changed or unidentifiable object starts over. Archive blocks retain their original hashes in the verification sequence.

The host atomically replaces a Windows DPAPI-protected library and separate protected checkpoints. It holds an exclusive library lock. It records scheduled instants in UTC and evaluates due times at launch and on each dispatcher tick. It creates no Windows service, scheduled task or startup registration.

## Consequences

A completed file appears only after transfer validation and close. Pausing can discard in-flight blocks. Changing a partial file or crashing before a new checkpoint is written can force a restart. A plain HTTP origin without a validator cannot guarantee reuse. Single-stream downloads and upload retries restart from the beginning. Portable state is protected for the current Windows account.
