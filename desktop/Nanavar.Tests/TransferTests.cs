using System.Collections.Concurrent;
using System.Net;
using FastDownload.Upload;
using FastDownload.Utilities;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nanavar.Core;

namespace Nanavar.Tests;

[TestClass]
public class TransferTests
{
    private readonly string folder = Directory.CreateTempSubdirectory("NanavarTests").FullName;
    private LibraryStore store = null!;
    private TransferEngine engine = null!;
    private WebApplication server = null!;
    private readonly ConcurrentBag<long> ranges = [];
    private byte[] data = [];
    private string etag = "\"one\"";
    private int delay;
    private int parallel;
    private int peak;
    private Uri Link(string path) => new(server.Urls.Single() + "/" + path);

    [TestInitialize]
    public async Task Start()
    {
        store = new(folder);
        engine = new(store);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        server = builder.Build();
        server.Run(async ctx =>
        {
            if (ctx.Request.Path == "/stream")
            {
                await ctx.Response.Body.WriteAsync(data);
                return;
            }
            var file = data;
            var range = ctx.Request.GetTypedHeaders().Range?.Ranges.Single();
            if (range == null || file.Length == 0)
            {
                if (range != null) ctx.Response.StatusCode = 416;
                return;
            }
            var start = (int)range.From!.Value;
            var length = (int)range.To!.Value - start + 1;
            if (length > 100)
            {
                ranges.Add(start);
                var count = Interlocked.Increment(ref parallel);
                peak = Math.Max(peak, count);
                await Task.Delay(delay);
                Interlocked.Decrement(ref parallel);
            }
            ctx.Response.StatusCode = 206;
            ctx.Response.Headers.ETag = ctx.Request.Path == "/changed" && length > 100 ? "\"changed\"" : etag;
            ctx.Response.ContentLength = length;
            ctx.Response.Headers.ContentRange = $"bytes {start}-{range.To}/{file.Length}";
            if (ctx.Request.Path == "/paced" && length == file.Length)
            {
                for (int i = 0; i < length; i += 16384)
                {
                    await ctx.Response.Body.WriteAsync(file.AsMemory(i, 16384));
                    await Task.Delay(65);
                }
                return;
            }
            if (ctx.Request.Path == "/retry" && length == file.Length && ranges.Count == 1)
            {
                await ctx.Response.Body.WriteAsync(file.AsMemory(0, length / 2));
                await Task.Delay(250);
                ctx.Abort();
                return;
            }
            await ctx.Response.Body.WriteAsync(file.AsMemory(start, length));
        });
        await server.StartAsync();
    }

    [TestCleanup]
    public async Task Stop()
    {
        await server.DisposeAsync();
        // Windows can finish releasing image and library handles just after a
        // child exits. Retry only this fixture's unique temporary directory.
        for (int attempt = 0; ; attempt++)
        {
            try { Directory.Delete(folder, true); break; }
            catch (IOException) when (attempt < 25) { await Task.Delay(100); }
        }
    }

    private Transfer Job(string name = "file", TransferOptions? options = null) => new()
    {
        Remote = Link(name), LocalPath = Path.Combine(folder, name),
        Options = options ?? new() { Connections = 3, ChunkMb = 1 }, QueueId = Guid.NewGuid()
    };

    private async Task Execute(Transfer job, CancellationToken token = default)
        => await engine.ExecuteAsync(job, _ => { }, token).WaitAsync(TimeSpan.FromSeconds(30));

    [TestMethod]
    [DataRow(0, "file")]
    [DataRow(1, "file")]
    [DataRow(12345, "stream")]
    [DataRow(3145729, "file")]
    public async Task PreservesExactBytesAndRefusesToOverwrite(int length, string name)
    {
        data = new byte[length];
        Random.Shared.NextBytes(data);
        var job = Job(name);
        await Execute(job);
        Assert.IsTrue(data.AsSpan().SequenceEqual(File.ReadAllBytes(job.LocalPath)));
        Assert.IsFalse(File.GetAttributes(job.LocalPath).HasFlag(FileAttributes.SparseFile));
        await Assert.ThrowsExactlyAsync<InputError>(() => Execute(job));
    }

    [TestMethod]
    public async Task SpeedAndProgressAdvanceWhileOneBlockIsStillArriving()
    {
        data = new byte[512 * 1024];
        Random.Shared.NextBytes(data);
        var library = store.Load();
        var job = Batch.CreateDownloads([Link("paced")], folder, library, library.Queues.Single().Id, [], null,
            new() { Connections = 1, Adaptive = false }).Single();
        library.Transfers.Add(job);
        var manager = new QueueManager(library, engine);
        var seen = new HashSet<long>();
        try
        {
            for (int i = 0; i < 250; i++)
            {
                manager.Tick(DateTimeOffset.UtcNow);
                if (manager.Active == 0) break;
                if (job.ProgressBytes > 0 && job.ProgressBytes < data.Length && job.Speed > 0)
                {
                    Assert.AreEqual(0L, job.Bytes, "In-flight data must not enter the resume checkpoint.");
                    Assert.IsTrue(job.Percent is > 0 and < 100);
                    seen.Add(job.ProgressBytes);
                }
                await Task.Delay(50);
            }
            Assert.IsTrue(seen.Count >= 5, $"Only {seen.Count} mid-block updates");
            Assert.AreEqual(TransferState.Done, job.State);
            Assert.AreEqual(0d, job.Speed);
            Assert.AreEqual(100d, job.Percent);
            Assert.IsTrue(data.AsSpan().SequenceEqual(File.ReadAllBytes(job.LocalPath)));
        }
        finally { await manager.StopAsync(); }
    }

    [TestMethod]
    public async Task RetriedRangeCountsNetworkTrafficWithoutInflatingProgress()
    {
        data = new byte[512 * 1024];
        var samples = new List<ProgressSample>();
        await engine.ExecuteAsync(Job("retry", new() { Adaptive = false }), samples.Add, default)
            .WaitAsync(TimeSpan.FromSeconds(30));
        Assert.IsTrue(samples.Last().NetworkBytes > data.Length);
        Assert.AreEqual((long)data.Length, samples.Last().ReceivedBytes);
        Assert.IsTrue(samples.All(s => s.ReceivedBytes <= data.Length));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PausePreservesOnlyWrittenBlocksForTheSameEntity(bool change)
    {
        data = new byte[12 * 1024 * 1024 + 37];
        Random.Shared.NextBytes(data);
        var job = Job();
        delay = 100;
        using var stop = new CancellationTokenSource();
        await Assert.ThrowsAsync<Exception>(async () => await engine.ExecuteAsync(job, sample =>
        {
            if (sample.Bytes > 0) stop.Cancel();
        }, stop.Token).WaitAsync(TimeSpan.FromSeconds(15)));
        Assert.IsFalse(File.Exists(job.LocalPath));
        Assert.IsTrue(File.Exists(job.PartialPath));
        Assert.IsTrue(peak is >= 2 and <= 3);
        if (change)
        {
            etag = "\"two\"";
            Random.Shared.NextBytes(data);
        }
        ranges.Clear();
        delay = 0;
        await Execute(job);
        Assert.AreEqual(change, ranges.Contains(0));
        Assert.IsTrue(data.AsSpan().SequenceEqual(File.ReadAllBytes(job.LocalPath)));
    }

    [TestMethod]
    public async Task RejectsMidTransferEntityChanges()
    {
        data = new byte[2 * 1024 * 1024 + 7];
        var job = Job("changed");
        await Assert.ThrowsAsync<Exception>(() => Execute(job));
        Assert.IsFalse(File.Exists(job.LocalPath));
    }

    [TestMethod]
    public async Task SparseZeroSkippingHandlesUnalignedTail()
    {
        data = new byte[3 * 1024 * 1024 + 1];
        data[12345] = 10;
        data[^1] = 11;
        var job = Job(options: new() { SkipZeros = true, ChunkMb = 1, Adaptive = false });
        await Execute(job);
        Assert.IsTrue(data.AsSpan().SequenceEqual(File.ReadAllBytes(job.LocalPath)));
    }

    [TestMethod]
    [DataRow(SparseHandlingMode.SkipHoles)]
    [DataRow(SparseHandlingMode.Compact)]
    public async Task SparseArchiveRestoresHolesAndRejectsAnotherManifest(SparseHandlingMode mode)
    {
        var original = new byte[5 * 1024 * 1024 + 17];
        original[4096] = 123;
        original[^1] = 45;
        data = original;
        var source = Job("source.bin", new() { SkipZeros = true, ChunkMb = 1, Adaptive = false });
        await Execute(source);
        Assert.IsTrue(File.GetAttributes(source.LocalPath).HasFlag(FileAttributes.SparseFile));
        var archive = Path.Combine(folder, "sparse.fd");
        var upload = new Transfer
        {
            Upload = true, Remote = new Uri(archive), LocalPath = source.LocalPath, QueueId = Guid.NewGuid(),
            Options = new() { SparseMode = mode, ChunkMb = 1, Checksum = BuildXL.Cache.ContentStore.Hashing.HashType.SHA256 }
        };
        await Execute(upload);
        data = File.ReadAllBytes(archive);
        var manifest = store.Manifest(upload.Id);
        var options = new TransferOptions { ExpectedManifest = manifest };
        var restored = Job("restored.bin", options);
        await Execute(restored);
        Assert.IsTrue(original.AsSpan().SequenceEqual(File.ReadAllBytes(restored.LocalPath)));
        Assert.IsTrue(File.GetAttributes(restored.LocalPath).HasFlag(FileAttributes.SparseFile));
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(manifest))!;
        json["CorrelationId"] = Guid.NewGuid().ToString();
        File.WriteAllText(manifest, json.ToJsonString());
        var other = Job("other.bin", options);
        var error = await Assert.ThrowsExactlyAsync<InputError>(() => Execute(other));
        Assert.AreEqual("ManifestMismatch", error.Message);
        Assert.IsFalse(File.Exists(other.LocalPath));
    }

    [TestMethod]
    [DataRow(CompressionAlgorithm.None)]
    [DataRow(CompressionAlgorithm.Brotli)]
    [DataRow(CompressionAlgorithm.Deflate)]
    [DataRow(CompressionAlgorithm.GZip)]
    [DataRow(CompressionAlgorithm.Zstd)]
    [DataRow(CompressionAlgorithm.Lz4)]
    public async Task UploadManifestAndDeduplicatedDownload(CompressionAlgorithm compression)
    {
        var original = new byte[3 * 1024 * 1024 + 1111];
        Random.Shared.NextBytes(original.AsSpan(0, 1024 * 1024));
        var source = Path.Combine(folder, "original.dat");
        File.WriteAllBytes(source, original);
        var package = Path.Combine(folder, "upload.bin");
        var upload = new Transfer
        {
            Upload = true, Remote = new Uri(package), LocalPath = source, QueueId = Guid.NewGuid(),
            Options = new() { Compression = compression, ChunkMb = 1 }
        };
        await Execute(upload);
        data = File.ReadAllBytes(package);
        var job = Job(options: new() { ExpectedManifest = store.Manifest(upload.Id), Deduplicate = true });
        await Execute(job);
        Assert.IsTrue(original.AsSpan().SequenceEqual(File.ReadAllBytes(job.LocalPath)));
        Assert.AreEqual(File.ReadAllText(store.Manifest(upload.Id)), File.ReadAllText(store.Manifest(job.Id)));
    }

    [TestMethod]
    public async Task DueBatchDrainsThroughAnActualQueueAndReportsErrors()
    {
        data = new byte[700123];
        Random.Shared.NextBytes(data);
        var library = store.Load();
        var group = library.Queues.Single();
        group.Limit = 1;
        var due = DateTimeOffset.UtcNow.AddMinutes(10);
        library.Transfers.AddRange(Batch.CreateDownloads([Link("first"), Link("changed"), Link("last")],
            folder, library, group.Id, ["batch"], due, new()));
        store.Save(library);
        library = store.Load();
        var manager = new QueueManager(library, engine);
        manager.Tick(due.AddSeconds(-1));
        Assert.AreEqual(0, manager.Active);
        for (int i = 0; i < 500; i++)
        {
            manager.Tick(due);
            Assert.IsTrue(manager.Active <= 1);
            if (manager.Active == 0) break;
            await Task.Delay(20);
        }
        Assert.AreEqual(TransferState.Done, library.Transfers.First().State);
        Assert.AreEqual(TransferState.Error, library.Transfers[1].State);
        Assert.AreEqual(TransferState.Done, library.Transfers.Last().State);
        Assert.IsTrue(data.AsSpan().SequenceEqual(File.ReadAllBytes(library.Transfers.Last().LocalPath)));
    }

    [TestMethod]
    public async Task RoutesBothProbeAndBlocksThroughCustomProxy()
    {
        data = new byte[2 * 1024 * 1024 + 27];
        Random.Shared.NextBytes(data);
        var job = new Transfer
        {
            Remote = new Uri("http://target.invalid/proxy.bin"), QueueId = Guid.NewGuid(),
            LocalPath = Path.Combine(folder, "proxy.bin"), Options = new() { Proxy = server.Urls.Single() }
        };
        await Execute(job);
        Assert.IsTrue(ranges.Count > 1);
        Assert.IsTrue(data.AsSpan().SequenceEqual(File.ReadAllBytes(job.LocalPath)));
    }

    [TestMethod]
    public async Task BandwidthLimitWorksWithBlocksLargerThanOneSecondOfData()
    {
        data = new byte[2 * 1024 * 1024];
        Random.Shared.NextBytes(data);
        var job = Job(options: new() { MaxMbps = 1, MinMbps = 1, Adaptive = false });
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await Execute(job);
        Assert.IsTrue(watch.ElapsedMilliseconds >= 700);
        Assert.IsTrue(data.AsSpan().SequenceEqual(File.ReadAllBytes(job.LocalPath)));
    }

    [TestMethod]
    [DataRow("NANAVAR_TEST_EXE")]
    [DataRow("NANAVAR_INSTALLED_EXE")]
    public async Task PublishedApplicationCanDownloadInIsolation(string variable)
    {
        var source = Environment.GetEnvironmentVariable(variable);
        if (source == null)
            Assert.Inconclusive($"Set {variable} to the published application.");
        data = new byte[4 * 1024 * 1024 + 37];
        Random.Shared.NextBytes(data);
        var path = source;
        if (variable == "NANAVAR_TEST_EXE")
        {
            path = Path.Combine(folder, "Nanavar.exe");
            File.Copy(source, path);
        }
        var library = store.Load();
        library.Transfers.AddRange(Batch.CreateDownloads([Link("portable.bin")], folder, library,
            library.Queues.Single().Id, [], null, new()));
        store.Save(library);
        var info = new System.Diagnostics.ProcessStartInfo(path)
        {
            WorkingDirectory = folder, WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
            UseShellExecute = false
        };
        info.Environment["NANAVAR_DATA"] = folder;
        using var process = System.Diagnostics.Process.Start(info)!;
        try
        {
            for (int i = 0; i < 600 && !process.HasExited; i++)
            {
                await Task.Delay(100);
                if (store.Load().Transfers.Single().State == TransferState.Done) break;
            }
            var result = store.Load().Transfers.Single();
            Assert.AreEqual(TransferState.Done, result.State, result.Error);
            Assert.IsTrue(data.AsSpan().SequenceEqual(File.ReadAllBytes(result.LocalPath)));
        }
        finally
        {
            if (!process.HasExited) process.Kill();
            await process.WaitForExitAsync();
        }
    }

    [TestMethod]
    public async Task RawUploadHasNoFooter()
    {
        data = new byte[4 * 1024 * 1024 + 31];
        Random.Shared.NextBytes(data);
        var source = Path.Combine(folder, "source");
        var output = Path.Combine(folder, "raw");
        File.WriteAllBytes(source, data);
        await Execute(new Transfer
        {
            Upload = true, Remote = new Uri(output), LocalPath = source,
            QueueId = Guid.NewGuid(), Options = new() { Raw = true, ChunkMb = 1 }
        });
        Assert.IsTrue(data.AsSpan().SequenceEqual(File.ReadAllBytes(output)));
    }
}
