# WS1 · Transfer engine

**Status** Implemented. Local HTTP and archive tests run on Windows. Cloud, multi-machine and Hyper-V checks are open.

## Acceptance criteria

| Feature | Behavior and defaults | UI |
| --- | --- | --- |
| Parallel ranges | Probe byte zero, inspect the archive footer and validate returned ranges. Up to 8 workers pull pending segments. Plain files start with a maximum of 8 MiB and use smaller aligned segments toward the end. Fixed chunks are available. | New download → Performance |
| Live progress | Read payload bytes within each range. Estimate speed over three seconds using a monotonic clock. Retries count toward bandwidth and each range advances progress only once. Resume checkpoints include completed writes only. | Transfer row and status bar |
| Direct writes | Use unbuffered write-through on Windows. Allocate a sparse staging file, trim alignment padding and clear its sparse flag for dense results. | Disk & integrity |
| Write pipeline | Two writers, two decoders, two buffers per batch and two pending writes per writer. Async I/O is optional. | Disk & integrity |
| Bandwidth | Each download has an independent cap. Zero disables the cap. The minimum is the lower bound for adaptive throttling after service retries. Throughput depends on the network, server and storage. UI MB values use powers of 1024. | Performance |
| Timeouts | Default chunk timeout of 10 minutes. No overall time limit by default. | Performance or Blocks |
| Sparse files | Optionally skip zero regions and trim aligned edges. Archives with sparse mappings use their recorded regions. Deduplicate ordinary archive blocks by raw hash. | Disk & integrity |
| Uploads | Stage Azure block blobs with four workers and 8 MiB blocks by default. Raw mode writes only source bytes. Archive mode writes a FastDownload footer. Overwrite requires confirmation. | Upload → Blocks |
| Compression | Choose None, GZip, Deflate, Brotli, Lz4 or Zstd. Select fastest, optimal or smallest size and sparse handling of None, SkipHoles or Compact. | Upload → Blocks |
| Integrity | Select supported BuildXL raw and compressed hash types. Defaults are SHA256 and Murmur. The reader checks compressed bytes, expanded data and the archive block sequence. | Upload → Blocks |
| Manifests | Export the FastDownload V0 JSON from a block archive. Import the JSON to require the remote archive to match it before writing. Plain HTTP downloads use a separate automatic resume checkpoint. | Transfer menu → Export manifest, New download → Disk & integrity |
| Outbound proxy | Use HTTP, HTTPS, SOCKS4 or SOCKS5 for probes, metadata and data requests. An empty URL follows the system default. | Settings or Network |
| Shared concurrency | Supply the same writable Azure Blob folder URL across participating computers. Defaults are 3 slots, 30 s keep-alive, 5 s polling and 1% cleanup probability. | Network |
| Proxy chain | Opt in per transfer. Supply the semaphore folder, common scope and chunk size, free listening port, protocol, buffer and shutdown delay. Fixed ranges keep peer indexes compatible. | Peer sharing |

## Operational notes

Use a time-limited Azure SAS URL with the required read and write permissions or a managed identity for Azure uploads and semaphore access. Private downloads should include their own read SAS. The outbound download proxy is distinct from the peer server. Sharing exposes chunks on the configured port on all interfaces. Use only on a trusted network with appropriately restricted firewall access. HTTPS is the default. Plain HTTP exposes the contents on the network.

Ordinary non-range HTTP servers fall back to a sequential stream with no segmented resume. Single-stream mode cannot validate an embedded FastDownload archive or serve the peer chain. Limits and write-through still apply. A block archive uses the producer's block boundaries. Deduplication is skipped for sparse mappings and peer chains.

## Verification

- [x] Loopback tests cover one byte, zero bytes, uneven tails, a non-range server, a proxy, a low bandwidth cap, zero skipping, cancellation and replacement of the source entity.
- [x] A slow single block reports intermediate progress and speed before its first disk write. A dropped connection retries without inflating progress. A prolonged stall clears the rate.
- [x] Local archive round trips cover every compressor, raw byte output, compact and skipped sparse regions, and rejection of a mismatched manifest.
- [x] Completed ordinary transfers have no sparse attribute. The sparse archive tests check that holes survive a round trip.
- [x] Upstream tests cover the Azure emulator, block storage, rate adjustment and peer HTTP and HTTPS.
- [x] Verify the emulator grants three slots to 12 competing clients. A missing entry cannot acquire a slot, and cancelling a blocked acquisition releases the waiter.
- [ ] On two machines, verify common scope, retry after disconnect and peer traffic counters with a disposable Azure folder.
- [ ] Check mounting a completed non-sparse VHD with Hyper-V.
- [x] Compare queue limits, connections and segment sizes in a local benchmark.

## Local benchmark · 2026-12-26

The in-process Windows engine fetched three copies of the same 64 MiB + 512 byte payload from a loopback HTTP range server. Each run transferred 201,328,128 payload bytes. The server waited 20 ms per data range. Adaptive segmentation and direct writes were enabled. After one warm-up run, the harness sampled process memory every 5 ms, checked every output byte and verified the files had no sparse attribute.

| Concurrent files | Connections per file | Segment cap | Elapsed | Rate | Peak working set | Retries |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 1 | 8 MiB | 1,855 ms | 103.5 MiB/s | 429 MiB | 0 |
| 1 | 4 | 4 MiB | 1,167 ms | 164.4 MiB/s | 497 MiB | 0 |
| 1 | 8 | 8 MiB | 1,051 ms | 182.5 MiB/s | 527 MiB | 0 |
| 3 | 8 | 8 MiB | 603 ms | 318.2 MiB/s | 551 MiB | 0 |
| 3 | 4 | 4 MiB | 466 ms | 411.2 MiB/s | 613 MiB | 0 |

These are individual local observations. The shared process included the server, source bytes and retained memory from earlier runs. Actual throughput and memory use depend on the network, disk, file size and server.
