using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using FastDownload.Download;
using FastDownload.Shared.Manifest.V0;
using FastDownload.Utilities;

namespace Nanavar.Core;

internal sealed class DownloadSession(Transfer job, LibraryStore store) : IDownloadSession
{
    private sealed record Snapshot(string Validator, long RemoteSize, uint ChunkSize, long LocalSize,
        DateTime LastWrite, int[] Completed, long Bytes);

    private readonly HashSet<int> completed = [];
    private string? validator;
    private uint size;
    private long bytes;
    private long networkBytes;
    private long receivedBytes;
    private long remoteSize;
    public long Bytes => Interlocked.Read(ref bytes);
    public long NetworkBytes => Interlocked.Read(ref networkBytes);
    public long ReceivedBytes => Interlocked.Read(ref receivedBytes);
    public long? Total { get; private set; }
    public HttpClientSettings ClientSettings { get; } = new(null) { Proxy = CreateProxy(job.Options.Proxy) };

    private static IWebProxy? CreateProxy(string value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        var uri = new Uri(value);
        var proxy = new WebProxy(new UriBuilder(uri) { UserName = "", Password = "" }.Uri);
        if (uri.UserInfo.Length != 0)
        {
            var credentials = uri.UserInfo.Split(':', 2);
            proxy.Credentials = new NetworkCredential(Uri.UnescapeDataString(credentials[0]),
                credentials.Length == 2 ? Uri.UnescapeDataString(credentials[1]) : "");
        }
        return proxy;
    }

    public bool Begin(RemoteFileMetadata metadata, uint chunkSize)
    {
        var manifest = metadata.Manifest;
        if (job.Options.ExpectedManifest != "")
        {
            using var stream = File.OpenRead(job.Options.ExpectedManifest);
            var expected = Manifest.ReadAsync(stream, default).GetAwaiter().GetResult();
            if (manifest == null || expected.ToJsonString() != manifest.ToJsonString())
                throw new InputError("ManifestMismatch");
        }
        if (manifest != null)
        {
            Validate(manifest, metadata.FileSizeBytes);
            File.WriteAllText(store.Manifest(job.Id), manifest.ToJsonString());
        }
        else File.Delete(store.Manifest(job.Id));

        remoteSize = metadata.FileSizeBytes;
        size = chunkSize;
        Total = manifest?.TotalSparseWrittenBytes ?? manifest?.RawSize ?? remoteSize;
        validator = manifest?.Hash.ToString() ?? metadata.ETag ?? metadata.LastModified?.ToString("O");
        var checkpoint = store.Checkpoint(job.Id);
        var partial = new FileInfo(job.PartialPath);
        if (validator == null || !partial.Exists || !File.Exists(checkpoint)) return false;
        try
        {
            var snapshot = LibraryStore.Read<Snapshot>(checkpoint);
            if (snapshot.Validator != validator || snapshot.RemoteSize != remoteSize || size != snapshot.ChunkSize ||
                partial.Length != snapshot.LocalSize || partial.LastWriteTimeUtc != snapshot.LastWrite) return false;
            completed.UnionWith(snapshot.Completed);
            bytes = receivedBytes = snapshot.Bytes;
            return true;
        }
        catch (Exception e) when (e is CryptographicException or JsonException or InvalidDataException)
        {
            return false;
        }
    }

    private static void Validate(Manifest manifest, long length)
    {
        if (manifest.RawSize < 0 || manifest.RawBlockSize is <= 0 or > 536870912 ||
            (manifest.RawSize != 0 && manifest.Blocks.Count == 0)) throw new InvalidDataException();
        long end = 0;
        foreach (var block in manifest.Blocks.OrderBy(b => b.RawSlice.Offset))
        {
            var source = block.CompressedSlice;
            var raw = block.RawSlice;
            if (source.Offset < 0 || source.Length <= 0 || source.Length > manifest.RawBlockSize ||
                source.Offset > length - source.Length || raw.Length <= 0 || raw.Length > manifest.RawBlockSize ||
                raw.Offset < end || (!manifest.IsSparse && raw.Offset != end) ||
                (block.SparseRegions == null && raw.Offset > manifest.RawSize - raw.Length))
                throw new InvalidDataException();
            end = checked(raw.Offset + raw.Length);
            if (block.SparseRegions is { } regions &&
                (!manifest.IsSparse || regions.Sum(s => s.Length) != raw.Length ||
                 regions.Any(s => s.Offset < 0 || s.Length <= 0 || s.Offset > manifest.RawSize - s.Length)))
                throw new InvalidDataException();
        }
        if (!manifest.IsSparse && end != manifest.RawSize) throw new InvalidDataException();
    }

    public bool IsComplete(int index) => completed.Contains(index);

    public void Received(int payload, long logical)
    {
        Interlocked.Add(ref networkBytes, payload);
        Interlocked.Add(ref receivedBytes, logical);
    }

    public void Complete(int index, long length)
    {
        lock (completed)
        {
            if (completed.Add(index)) Interlocked.Add(ref bytes, length);
        }
    }

    // Called only after FastDownload has drained workers and closed every handle.
    public void Save()
    {
        var file = new FileInfo(job.PartialPath);
        if (validator != null && file.Exists && completed.Count > 0)
            LibraryStore.Save(store.Checkpoint(job.Id),
                new Snapshot(validator, remoteSize, size, file.Length, file.LastWriteTimeUtc, [.. completed], bytes));
    }
}
