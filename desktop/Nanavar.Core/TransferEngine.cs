using System.Diagnostics;
using System.Net;
using BuildXL.Cache.ContentStore.Hashing;
using FastDownload.Download;
using FastDownload.Upload;
using FastDownload.Utilities;

namespace Nanavar.Core;

public sealed record ProgressSample(long Bytes, long? Total, long NetworkBytes, long PeerBytes = 0,
    int Blocks = 0, int Retries = 0, bool Streaming = false, long? ReceivedBytes = null);

public interface ITransferEngine
{
    Task ExecuteAsync(Transfer job, Action<ProgressSample> report, CancellationToken token);
}

public sealed class TransferEngine(LibraryStore store) : ITransferEngine
{
    public static HashType[] HashTypes { get; } = Enum.GetValues<HashType>().Where(type =>
    {
        if (type == HashType.Unknown) return false;
        try { return HashInfoLookup.GetContentHasher(type) != null; }
        catch (Exception) { return false; }
    }).ToArray();

    public async Task ExecuteAsync(Transfer job, Action<ProgressSample> report, CancellationToken token)
    {
        var options = job.Options;
        options.Validate();
        Globals.CorrelationId = job.Id.ToString();
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        if (options.TimeoutMinutes > 0) lifetime.CancelAfter(TimeSpan.FromMinutes(options.TimeoutMinutes));
        var stats = new Statistics();
        try
        {
            if (job.Upload)
            {
                var total = new FileInfo(job.LocalPath).Length;
                var args = new UploadArguments
                {
                    CorrelationId = Globals.CorrelationId, Path = job.LocalPath, Uri = job.Remote,
                    BlockSize = (long)options.ChunkMb << 20, MaximumUploadConcurrency = options.Connections,
                    Compression = options.Compression, CompressionLevel = options.Level, Overwrite = options.Overwrite,
                    UncompressedHashType = options.Hash, CompressedHashType = options.Checksum,
                    SparseHandling = options.SparseMode, Raw = options.Raw, Statistics = stats,
                    ManifestPath = options.Raw ? null : store.Manifest(job.Id)
                };
                await Observe(UploadCommand.ExecuteAsync(args, stats, lifetime, lifetime.Token),
                    () => new(stats.Read("RawBytesUploaded") ?? 0, total, stats.Read(Counters.BytesUploaded),
                        Blocks: (int)stats.Read(Counters.ChunksUploadSucceeded)), report);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(job.LocalPath)!);
            if (Path.Exists(job.LocalPath)) throw new InputError("AlreadyExists");
            var session = new DownloadSession(job, store);
            var download = new DownloadArguments
            {
                Session = session, Statistics = stats, CorrelationId = Globals.CorrelationId,
                Uri = job.Remote, Path = job.PartialPath, ProgressIntervalSeconds = 1,
                MaximumDownloadConcurrency = (uint)options.Connections, ChunkSize = (uint)options.ChunkMb << 20,
                AdaptiveChunks = options.Adaptive && !options.Share, ChunkDownloadTimeoutMinutes = options.ChunkTimeoutMinutes,
                MaxWriteConcurrency = (uint)options.Writers, MaximumDecompressionConcurrency = (uint)options.Decoders,
                MaxContiguousBuffers = options.BatchSize, MaximumOutstandingWritesPerWriter = options.PendingWrites,
                WriteThrough = options.Direct, Async = options.AsyncIO, Sparse = options.Sparse,
                SkipZeroRegions = options.SkipZeros, DedupeDownloadChunks = options.Deduplicate && !options.Share,
                MinimumDownloadMbps = Math.Max(1, options.MinMbps), MaximumDownloadMbps = options.MaxMbps,
                GlobalDownloadSemaphoreFolderUri = options.Semaphore == "" ? null : new Uri(options.Semaphore),
                MaxConcurrentDownloaders = options.Slots, SemaphoreKeepAliveSeconds = (uint)options.KeepAliveSeconds,
                SemaphoreRecheckSeconds = (uint)options.RecheckSeconds, SemaphoreCleanupRatio = options.CleanupPercent / 100d,
                Port = options.Share ? (ushort)options.Port : (ushort)0, ProxyBufferSizeMb = options.CacheMb,
                ProxyScopeId = options.Scope, PendingShutdownDelaySeconds = options.ShutdownSeconds,
                ServerProtocol = options.Https ? DownloadArguments.HttpProtocol.https : DownloadArguments.HttpProtocol.http
            };
            try
            {
                await Observe(DownloadCommand.ExecuteAsync(download, stats, lifetime, lifetime.Token),
                    () => new(session.Bytes, session.Total, session.NetworkBytes,
                        stats.Read(Counters.PredecessorBytesDownloaded), (int)stats.Read(Counters.ChunksDownloadSucceeded),
                        (int)stats.Read(Counters.ChunkDownloadHttpRetry), ReceivedBytes: session.ReceivedBytes), report);
            }
            catch (RangeNotSupportedException) when (session.Total is null)
            {
                if (options.Share || options.ExpectedManifest != "") throw new InputError("RequiresRange");
                await SingleStream(job, session.ClientSettings, report, lifetime.Token);
            }
            catch
            {
                session.Save();
                throw;
            }
            File.Move(job.PartialPath, job.LocalPath, overwrite: false);
            File.Delete(store.Checkpoint(job.Id));
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new InputError("TimedOut");
        }
    }

    private static async Task Observe(Task operation, Func<ProgressSample> read, Action<ProgressSample> report)
    {
        while (!operation.IsCompleted)
        {
            report(read());
            await Task.WhenAny(operation, Task.Delay(100));
        }
        report(read());
        await operation;
    }

    // Non-range servers may omit Content-Length. Stream directly into the private
    // staging file, then publish only once end-of-stream has been reached.
    private static async Task SingleStream(Transfer job, HttpClientSettings settings, Action<ProgressSample> report, CancellationToken token)
    {
        var o = job.Options;
        await using var slot = o.Semaphore.Length == 0 ? null : new AzureBlobSemaphore(new Uri(o.Semaphore), token)
        {
            MaxSlots = o.Slots, CleanupRatio = o.CleanupPercent / 100d,
            KeepAliveTime = TimeSpan.FromSeconds(o.KeepAliveSeconds), RecheckInterval = TimeSpan.FromSeconds(o.RecheckSeconds)
        };
        if (slot != null) await slot.WaitAsync(token);
        using var client = settings.CreateHttpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        var interval = TimeSpan.FromMinutes(o.ChunkTimeoutMinutes);
        timeout.CancelAfter(interval);
        using var response = await client.GetAsync(job.Remote, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == HttpStatusCode.PartialContent) throw new InvalidDataException();
        var length = response.Content.Headers.ContentLength;
        await using var content = await response.Content.ReadAsStreamAsync(timeout.Token);
        await using var file = new FileStream(job.PartialPath, FileMode.Create, FileAccess.Write, FileShare.None, 1,
            FileOptions.Asynchronous | (o.Direct ? FileOptions.WriteThrough : 0));
        long done = 0;
        var buffer = new byte[128 * 1024];
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            timeout.CancelAfter(interval);
            int count = await content.ReadAsync(buffer, timeout.Token);
            if (count == 0) break;
            await file.WriteAsync(buffer.AsMemory(0, count), token);
            done += count;
            if (o.MaxMbps > 0)
            {
                var wait = done / (o.MaxMbps * 1048576d) - elapsed.Elapsed.TotalSeconds;
                if (wait > 0) await Task.Delay(TimeSpan.FromSeconds(wait), token);
            }
            report(new(done, length, done, Streaming: true));
        }
        if (length != null && done != length) throw new InvalidDataException();
        report(new(done, done, done, Streaming: true));
    }
}
