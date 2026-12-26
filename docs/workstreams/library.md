# WS2 · Library, queues and scheduler

**Status** Implemented. Storage and scheduling have automated tests.

## User flow

1. Add a URL, paste clipboard text or drop text on the main window. Split on whitespace, accept absolute HTTP(S) links and reject embedded user info. Strip fragments and ignore duplicate links in that batch.
2. Show the count and first output name before submission. Sanitize Windows filenames and reserve unique names within the library. A final rename refuses to replace an existing file.
3. Choose a queue, enter tags with English or Persian commas and optionally schedule a local date and 24-hour time. Tags are case-insensitive for filtering.
4. Browse downloads, uploads, scheduled, completed and failed transfers. Filter by queue, tag, status, name or host and toggle date order. Open the folder, inspect the transfer or edit the entry. Removing a row deletes its partial data and metadata and keeps completed files.

## State model

| From | Event | To |
| --- | --- | --- |
| New | Added with a future start | Scheduled |
| New or Scheduled | Ready for dispatch | Queued |
| Queued | Queue running and both limits allow | In progress |
| In progress | User pauses | Pausing, then Paused after workers drain |
| In progress | Queue stops | Queued until restarted |
| In progress | Commit succeeds or fails | Completed or Failed |
| Paused or Failed | Resume or retry | Queued |
| Interrupted | Next launch | Paused |

The default queue runs up to three transfers. The global default is six. Both limits accept 1–32. The dispatcher rotates among eligible queues and uses insertion order within each queue. A pending cancellation still occupies a slot. Jobs using the same local peer port are serialized. Lowering a limit lets existing work drain.

A schedule stores an absolute UTC time. A due transfer waits for a stopped queue until that queue starts. The scheduler runs inside Nanavar. Closing the app pauses active work. A missed scheduled transfer becomes eligible on the next launch.

## Verification

- [x] Batch validation, collisions, reserved names and duplicate removal.
- [x] Encrypted state round trip including Persian tags.
- [x] Queue rotation, simultaneous limits, future starts, stop and restart.
- [x] Simulate waking after a missed schedule with a changed UTC offset and a backward clock adjustment. The job starts once.
- [ ] Confirm suspend and wake behavior on physical Windows hardware.
