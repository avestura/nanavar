using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FastDownload.Upload;
using FastDownload.Utilities;
using Nanavar.Core;
using static Nanavar.Desktop.App;
using static Nanavar.Desktop.Ui;

namespace Nanavar.Desktop;

internal sealed class TransferDialog : Form
{
    public List<Transfer> Result { get; private set; } = [];

    public TransferDialog(Window owner, bool upload, TransferQueue group, string? tag, string input, bool scheduled)
        : base(owner, upload ? "NewUpload" : "NewDownload", upload ? "AddUpload" : "AddDownload", 670, 690)
    {
        var main = Page(upload ? "Upload" : "Downloads");
        var links = new TextBox
        {
            Text = input, AcceptsReturn = !upload, Height = upload ? 36 : 120, FlowDirection = FlowDirection.LeftToRight,
            TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalContentAlignment = upload ? VerticalAlignment.Center : VerticalAlignment.Top
        };
        TextBox path;
        if (upload)
        {
            path = Browse(main, "SourceFile", "");
            Field(main, "Target", links);
            Note(main, "UploadHelp");
        }
        else
        {
            Field(main, "Links", links);
            var feedback = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
            var count = Text("", 13, "Sub");
            var paste = Button(Label("\uE77F", T("Paste")), "Ghost", () =>
            {
                try { links.AppendText((links.Text.Length == 0 ? "" : Environment.NewLine) + Clipboard.GetText()); }
                catch { count.Text = T("ClipboardError"); }
            });
            DockPanel.SetDock(paste, Dock.Right);
            feedback.Children.Add(paste);
            feedback.Children.Add(count);
            main.Children.Add(feedback);
            void Preview()
            {
                try
                {
                    var parsed = Batch.Links(links.Text);
                    count.Foreground = Brush("Good");
                    count.Text = $"{T("UniqueLinks")}  {parsed.Count}   ·   {Batch.FileName(parsed.First())}";
                    count.TextWrapping = TextWrapping.NoWrap;
                    count.TextTrimming = TextTrimming.CharacterEllipsis;
                }
                catch (InputError) { count.Text = T(links.Text == "" ? "LinkHelp" : "InvalidLinks"); count.Foreground = Brush("Sub"); }
            }
            Preview();
            links.TextChanged += (_, _) => Preview();
            path = Browse(main, "Destination", Data.Folder, folder: true);
        }
        var (left, right) = Pair(main);
        var queues = Choice(left, "Queue", Data.Queues.Select(QueueName), Data.Queues.IndexOf(group));
        var tags = Box(right, "TagsInput", tag ?? "");
        var later = Schedule(main, scheduled ? DateTimeOffset.Now.AddHours(1) : null);
        var notice = Note(main, "QueueStopped");
        void UpdateNotice() => notice.Visibility = Data.Queues[queues.SelectedIndex].Running ? Visibility.Collapsed : Visibility.Visible;
        queues.SelectionChanged += (_, _) => UpdateNotice();
        UpdateNotice();

        var performance = Page(upload ? "Blocks" : "Performance");
        var (a, b) = Pair(performance);
        var connections = Number(a, "Connections", upload ? 4 : 8);
        var chunk = Number(b, upload ? "BlockSize" : "ChunkSize", 8);
        var memory = Note(performance, "Memory");
        void UpdateMemory()
        {
            if (int.TryParse(connections.Text, out var n) && int.TryParse(chunk.Text, out var mb))
                memory.Text = $"{T("Memory")}  {(long)n * mb} MB";
        }
        connections.TextChanged += (_, _) => UpdateMemory();
        chunk.TextChanged += (_, _) => UpdateMemory();
        UpdateMemory();
        var extra = upload ? UploadSettings(performance) : DownloadSettings(performance);
        var timeout = Number(performance, "Timeout", 0);

        Loaded += (_, _) => { if (upload) path.Focus(); else links.Focus(); };
        Apply = () =>
        {
            var options = extra() with { Connections = Read(connections), ChunkMb = Read(chunk), TimeoutMinutes = Read(timeout) };
            options.Validate();
            var selected = Data.Queues[queues.SelectedIndex].Id;
            var labels = Batch.Tags(tags.Text);
            var start = later();
            var urls = Batch.Links(links.Text);
            if (upload)
            {
                if (!File.Exists(path.Text)) throw new InputError("MissingFile");
                if (urls.Count != 1 || urls[0].Scheme != "https" || urls[0].Segments.Length < 3) throw new InputError("InvalidTarget");
                if (options.Overwrite && MessageBox.Show(this, T("ConfirmOverwrite"), "Nanavar",
                        MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                    throw new InputError("OverwriteDeclined");
                Result = [new Transfer
                {
                    Remote = urls[0], LocalPath = Path.GetFullPath(path.Text), Upload = true, Options = options,
                    QueueId = selected, StartAt = start, Tags = labels,
                    State = start == null ? TransferState.Queued : TransferState.Scheduled
                }];
            }
            else
            {
                if (options.ExpectedManifest != "" && urls.Count > 1) throw new InputError("OneManifest");
                Result = Batch.CreateDownloads(urls, path.Text.Trim(), Data, selected, labels, start, options).ToList();
            }
        };
    }

    private Func<TransferOptions> DownloadSettings(StackPanel speed)
    {
        var adaptive = Check(speed, "Adaptive", true);
        Note(speed, "AdaptiveHelp");
        var (limit, min) = Pair(speed);
        var maxRate = Number(limit, "MaxRate", 0);
        var minRate = Number(min, "MinRate", 0);
        Note(speed, "RateHelp");
        var chunkTimeout = Number(speed, "ChunkTimeout", 10);

        var disk = Page("Disk");
        var direct = Check(disk, "Direct", true);
        Note(disk, "DirectHelp");
        var sparse = Check(disk, "Sparse", true);
        var zeros = Check(disk, "Zeros");
        var dedupe = Check(disk, "Dedupe");
        var asyncIO = Check(disk, "AsyncIO");
        var (a, b) = Pair(disk);
        var writers = Number(a, "Writers", 2);
        var decoders = Number(b, "Decoders", 2);
        var (c, d) = Pair(disk);
        var batch = Number(c, "BatchSize", 2);
        var pending = Number(d, "Pending", 2);
        var expected = Browse(disk, "Expected", "", json: true);
        Note(disk, "ManifestHelp");

        var network = Page("Network");
        var proxy = Box(network, "Proxy", Data.Proxy, true);
        Note(network, "ProxyHelp");
        var semaphore = Box(network, "Semaphore", "", true);
        Note(network, "SemaphoreHelp");
        var (l, r) = Pair(network);
        var slots = Number(l, "Slots", 3);
        var keep = Number(r, "KeepAlive", 30);
        var (l2, r2) = Pair(network);
        var recheck = Number(l2, "Recheck", 5);
        var cleanup = Number(r2, "Cleanup", 1);

        var peers = Page("Peer");
        var share = Check(peers, "Share");
        Note(peers, "ShareHelp");
        var settings = new StackPanel { IsEnabled = false };
        share.Click += (_, _) => settings.IsEnabled = share.IsChecked == true;
        peers.Children.Add(settings);
        var scope = Box(settings, "Scope", "default");
        var (p, q) = Pair(settings);
        var port = Number(p, "Port", 8585);
        var protocol = Choice(q, "Protocol", ["HTTPS", "HTTP"]);
        var (x, y) = Pair(settings);
        var cache = Number(x, "Cache", 128);
        var delay = Number(y, "Delay", 5);
        Note(peers, "ShareWarning");

        return () => new()
        {
            Adaptive = adaptive.IsChecked == true, MaxMbps = Read(maxRate), MinMbps = Read(minRate),
            ChunkTimeoutMinutes = Read(chunkTimeout), Direct = direct.IsChecked == true,
            AsyncIO = asyncIO.IsChecked == true, Sparse = sparse.IsChecked == true,
            SkipZeros = zeros.IsChecked == true, Deduplicate = dedupe.IsChecked == true,
            Writers = Read(writers), Decoders = Read(decoders), BatchSize = Read(batch), PendingWrites = Read(pending),
            ExpectedManifest = expected.Text.Trim(), Proxy = proxy.Text.Trim(), Semaphore = semaphore.Text.Trim(),
            Slots = Read(slots), RecheckSeconds = Read(recheck), KeepAliveSeconds = Read(keep), CleanupPercent = Read(cleanup),
            Share = share.IsChecked == true, Scope = scope.Text.Trim(), Port = Read(port), Https = protocol.SelectedIndex == 0,
            CacheMb = Read(cache), ShutdownSeconds = Read(delay)
        };
    }

    private Func<TransferOptions> UploadSettings(StackPanel panel)
    {
        var overwrite = Check(panel, "Overwrite");
        var raw = Check(panel, "Raw");
        var archive = new StackPanel();
        panel.Children.Add(archive);
        raw.Click += (_, _) => archive.IsEnabled = !raw.IsChecked!.Value;
        var (a, b) = Pair(archive);
        var algorithms = Enum.GetValues<CompressionAlgorithm>();
        var levels = new[] { CompressionLevel.Fastest, CompressionLevel.Optimal, CompressionLevel.SmallestSize };
        var compression = Choice(a, "Compression", algorithms.Select(v => T(v.ToString())), Array.IndexOf(algorithms, CompressionAlgorithm.Brotli));
        var level = Choice(b, "Level", levels.Select(v => T(v.ToString())));
        var (c, d) = Pair(archive);
        var hashes = TransferEngine.HashTypes;
        var hash = Choice(c, "Hash", hashes.Select(v => v.ToString()), Array.IndexOf(hashes, BuildXL.Cache.ContentStore.Hashing.HashType.SHA256));
        var checksum = Choice(d, "Checksum", hashes.Select(v => v.ToString()), Array.IndexOf(hashes, BuildXL.Cache.ContentStore.Hashing.HashType.Murmur));
        var modes = Enum.GetValues<SparseHandlingMode>();
        var mode = Choice(archive, "SparseMode", modes.Select(v => T(v.ToString())));
        Note(archive, "ArchiveHelp");
        return () => new()
        {
            Overwrite = overwrite.IsChecked == true, Raw = raw.IsChecked == true,
            Compression = algorithms[compression.SelectedIndex], Level = levels[level.SelectedIndex],
            Hash = hashes[hash.SelectedIndex], Checksum = hashes[checksum.SelectedIndex], SparseMode = modes[mode.SelectedIndex]
        };
    }
}
