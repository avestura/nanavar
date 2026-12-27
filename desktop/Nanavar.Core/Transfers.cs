using System.IO.Compression;
using System.Text.Json.Serialization;
using BuildXL.Cache.ContentStore.Hashing;
using FastDownload.Upload;
using FastDownload.Utilities;

namespace Nanavar.Core;

public enum TransferState { Queued, Scheduled, InProgress, Pausing, Paused, Done, Error }
public enum Appearance { System, Light, Dark }

public sealed record TransferOptions
{
    public int Connections { get; init; } = 8;
    public int ChunkMb { get; init; } = 8;
    public bool Adaptive { get; init; } = true;
    public int Writers { get; init; } = 2;
    public int Decoders { get; init; } = 2;
    public int BatchSize { get; init; } = 2;
    public int PendingWrites { get; init; } = 2;
    public bool Direct { get; init; } = true;
    public bool AsyncIO { get; init; }
    public bool Sparse { get; init; } = true;
    public bool SkipZeros { get; init; }
    public bool Deduplicate { get; init; }
    public int TimeoutMinutes { get; init; } = 0;
    public int ChunkTimeoutMinutes { get; init; } = 10;
    public int MaxMbps { get; init; }
    public int MinMbps { get; init; }
    public string Proxy { get; init; } = "";
    public string Semaphore { get; init; } = "";
    public int Slots { get; init; } = 3;
    public int KeepAliveSeconds { get; init; } = 30;
    public int RecheckSeconds { get; init; } = 5;
    public int CleanupPercent { get; init; } = 1;
    public bool Share { get; init; }
    public string Scope { get; init; } = "default";
    public int Port { get; init; } = 8585;
    public int CacheMb { get; init; } = 128;
    public int ShutdownSeconds { get; init; } = 5;
    public bool Https { get; init; } = true;
    public string ExpectedManifest { get; init; } = "";
    public bool Raw { get; init; }
    public bool Overwrite { get; init; }
    public CompressionAlgorithm Compression { get; init; } = CompressionAlgorithm.Brotli;
    public CompressionLevel Level { get; init; } = CompressionLevel.Fastest;
    public HashType Hash { get; init; } = HashType.SHA256;
    public HashType Checksum { get; init; } = HashType.Murmur;
    public SparseHandlingMode SparseMode { get; init; }

    public void Validate()
    {
        if (Connections is < 1 or > 64 || ChunkMb is < 1 or > 256 ||
            Writers is < 1 or > 16 || Decoders is < 1 or > 32 || BatchSize is < 1 or > 16 ||
            PendingWrites is < 0 or > 32 || TimeoutMinutes is < 0 or > 43200 ||
            ChunkTimeoutMinutes is < 1 or > 1440) throw new InputError("InvalidLimits");
        if (MaxMbps < 0 || MinMbps < 0 || MinMbps > MaxMbps) throw new InputError("InvalidSpeed");
        if (Proxy.Length > 0 && (!Uri.TryCreate(Proxy, UriKind.Absolute, out var proxy) ||
            proxy.Scheme is not ("http" or "https" or "socks5" or "socks4") ||
            proxy.Host.Length == 0 || proxy.Port <= 0 || proxy.AbsolutePath != "/" ||
            proxy.Query.Length > 0 || proxy.Fragment.Length > 0))
            throw new InputError("InvalidProxy");
        if (Share && (Semaphore == "" || Port is < 1 or > 65535 || string.IsNullOrWhiteSpace(Scope) ||
                      CacheMb is < 1 or > 16384 || ShutdownSeconds is < 0 or > 3600))
            throw new InputError("InvalidShare");
        if (Semaphore != "" && (!Uri.TryCreate(Semaphore, UriKind.Absolute, out var blob) ||
            blob.Scheme != "https" || blob.AbsolutePath == "/" || Slots is < 1 or > 10000 ||
            KeepAliveSeconds is < 1 or > 3600 || RecheckSeconds is < 1 or > 3600 ||
            CleanupPercent is < 0 or > 100)) throw new InputError("InvalidBlob");
        if (ExpectedManifest != "" && !File.Exists(ExpectedManifest)) throw new InputError("InvalidManifest");
    }
}

public sealed class InputError(string key) : Exception(key);

public sealed class Transfer
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid QueueId { get; set; }
    public required Uri Remote { get; init; }
    public required string LocalPath { get; init; }
    public bool Upload { get; init; }
    public string[] Tags { get; set; } = [];
    public TransferOptions Options { get; init; } = new();
    public DateTimeOffset? StartAt { get; set; }
    public DateTimeOffset Created { get; init; } = DateTimeOffset.UtcNow;
    public TransferState State { get; set; }
    public string? Error { get; set; }
    public long Bytes { get; set; }
    public long? Total { get; set; }
    public bool Streaming { get; set; }
    public long PeerBytes { get; set; }
    public int Blocks { get; set; }
    public int Retries { get; set; }
    [JsonIgnore] public string Name => Path.GetFileName(LocalPath);
    [JsonIgnore] public string PartialPath => Path.Combine(Path.GetDirectoryName(LocalPath)!, $".nanavar-{Id:N}.part");
    [JsonIgnore] public double Speed { get; set; }
    // Only completed writes belong in the persisted library and resume checkpoint.
    [JsonIgnore] internal long ReceivedBytes { get; set; }
    [JsonIgnore] public long ProgressBytes => State == TransferState.InProgress ? Math.Max(Bytes, ReceivedBytes) : Bytes;
    [JsonIgnore] public double Percent => State == TransferState.Done ? 100 : Total > 0 ? Math.Min(99.9, 100d * ProgressBytes / Total.Value) : 0;
}

public sealed class TransferQueue
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public int Limit { get; set; } = 3;
    public bool Running { get; set; } = true;
}

public sealed class Library
{
    public List<TransferQueue> Queues { get; init; } = [new()];
    public List<Transfer> Transfers { get; init; } = [];
    public string Folder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    public Appearance Theme { get; set; }
    public string Language { get; set; } = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fa" ? "fa" : "en";
    public string Proxy { get; set; } = "";
    public int GlobalLimit { get; set; } = 6;
    public bool AutoUpdateCheck { get; set; }

    public void Recover()
    {
        foreach (var job in Transfers.Where(t => t.State is TransferState.InProgress or TransferState.Pausing))
            job.State = TransferState.Paused;
    }
}

public static class Batch
{
    public static List<Uri> Links(string text)
    {
        var list = new List<Uri>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Uri.TryCreate(line, UriKind.Absolute, out var link) || link.Scheme is not ("http" or "https")
                || link.UserInfo != "") throw new InputError("InvalidLinks");
            link = new Uri(link.GetLeftPart(UriPartial.Query));
            if (seen.Add(link.AbsoluteUri)) list.Add(link);
        }
        if (list.Count == 0) throw new InputError("InvalidLinks");
        return list;
    }

    public static string[] Tags(string text) => text.Split([',', '،'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public static string FileName(Uri uri)
    {
        var name = Uri.UnescapeDataString(uri.AbsolutePath.Split('/')[^1]);
        var invalid = Path.GetInvalidFileNameChars();
        name = new string(name.Select(c => invalid.Contains(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format ? '_' : c).ToArray());
        name = name[..Math.Min(160, name.Length)].Trim().TrimEnd('.', ' ');
        if (name.Length == 0) name = "download";
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(\.|$)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase)) name = "_" + name;
        return name;
    }

    public static IEnumerable<Transfer> CreateDownloads(IEnumerable<Uri> links, string folder, Library library,
        Guid queue, string[] tags, DateTimeOffset? when, TransferOptions options)
    {
        options.Validate();
        if (!Path.IsPathFullyQualified(folder) || File.Exists(folder)) throw new InputError("InvalidFolder");
        var reserved = library.Transfers.Select(t => t.LocalPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var uri in links)
        {
            var name = FileName(uri);
            var path = Path.Combine(folder, name);
            for (int i = 1; File.Exists(path) || Directory.Exists(path) || !reserved.Add(path); i++)
                path = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(name)} ({i}){Path.GetExtension(name)}");
            yield return new Transfer
            {
                Remote = uri, LocalPath = path, Tags = tags, StartAt = when, QueueId = queue,
                State = when == null ? TransferState.Queued : TransferState.Scheduled, Options = options
            };
        }
    }
}
